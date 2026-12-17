BEGIN;
CREATE VIEW v_low_stock AS
 SELECT b.book_id, b.isbn, b.title, a.full_name AS author, b.quantity, b.min_quantity,
        b.min_quantity - b.quantity AS shortage
 FROM books b JOIN authors a USING(author_id)
 WHERE b.quantity <= b.min_quantity ORDER BY shortage DESC, b.book_id;
CREATE VIEW v_discounted_books AS
 SELECT book_id,isbn,title,price,discount,round(price*(1-discount/100),2) AS discounted_price,quantity
 FROM books WHERE discount>0 ORDER BY discount DESC,book_id;
CREATE VIEW v_reorder AS
 SELECT b.publisher_id, b.book_id, b.title, l.quantity, l.min_quantity,
        greatest(0,l.shortage+1-coalesce(q.pending,0))::int AS needed
 FROM v_low_stock l JOIN books b USING(book_id)
 LEFT JOIN (SELECT i.book_id,sum(i.quantity) AS pending FROM order_items i
            JOIN orders o USING(order_id) WHERE o.status='OPEN' GROUP BY i.book_id) q USING(book_id);
CREATE FUNCTION fn_apply_movement() RETURNS trigger LANGUAGE plpgsql
 SECURITY DEFINER SET search_path = pg_catalog, public, pg_temp AS $$
DECLARE available int; delta int;
BEGIN
 -- Для одной книги все склады используют общую блокировку карточки.
 PERFORM 1 FROM public.books WHERE book_id=NEW.book_id FOR UPDATE;
 SELECT quantity INTO available FROM public.warehouse_stock
    WHERE warehouse_id=NEW.warehouse_id AND book_id=NEW.book_id FOR UPDATE;
 available := coalesce(available,0);
 delta := CASE WHEN NEW.movement_type='IN' THEN NEW.quantity ELSE -NEW.quantity END;
 IF available+delta < 0 THEN
    RAISE EXCEPTION 'Недостаточно товара на складе: доступно %, требуется %',available,NEW.quantity;
 END IF;
 INSERT INTO public.warehouse_stock(warehouse_id,book_id,quantity)
 VALUES (NEW.warehouse_id,NEW.book_id,available+delta)
 ON CONFLICT(warehouse_id,book_id) DO UPDATE SET quantity=excluded.quantity;
 UPDATE public.books SET quantity=quantity+delta WHERE book_id=NEW.book_id;
 RETURN NEW;
END $$;
CREATE TRIGGER trg_apply_movement AFTER INSERT ON stock_movements
 FOR EACH ROW EXECUTE FUNCTION fn_apply_movement();
CREATE FUNCTION check_author() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
 IF TG_TABLE_NAME='book_authors' THEN
  IF NEW.author_id=(SELECT author_id FROM books WHERE book_id=NEW.book_id FOR UPDATE) THEN
   RAISE EXCEPTION 'Основной автор уже указан в карточке';
  END IF;
 ELSIF EXISTS(SELECT 1 FROM book_authors WHERE book_id=NEW.book_id AND author_id=NEW.author_id) THEN
  RAISE EXCEPTION 'Сначала исключите выбранного автора из соавторов';
 END IF;
 RETURN NEW;
END $$;
CREATE TRIGGER check_extra BEFORE INSERT OR UPDATE ON book_authors FOR EACH ROW EXECUTE FUNCTION check_author();
CREATE TRIGGER check_main BEFORE UPDATE OF author_id ON books FOR EACH ROW EXECUTE FUNCTION check_author();
-- По каждой позиции заказываем до уровня минимум + 1 с учётом открытых заказов.
CREATE FUNCTION place_order(pub int, employee int) RETURNS int LANGUAGE plpgsql AS $$
DECLARE result int;
BEGIN
 IF NOT EXISTS(SELECT 1 FROM users u JOIN roles r USING(role_id) WHERE u.user_id=employee AND u.is_active
  AND r.role_name IN ('Администратор','Кладовщик')) THEN RAISE EXCEPTION 'Недостаточно прав'; END IF;
 PERFORM pg_advisory_xact_lock(841,pub);
 INSERT INTO orders(publisher_id,user_id) VALUES(pub,employee) RETURNING order_id INTO result;
 INSERT INTO order_items(order_id,book_id,quantity)
 SELECT result,book_id,needed FROM v_reorder WHERE publisher_id=pub AND needed>0;
 IF NOT FOUND THEN RAISE EXCEPTION 'Нет позиций для нового заказа'; END IF;
 RETURN result;
END $$;
COMMIT;
