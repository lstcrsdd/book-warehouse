-- Запуск на исходных данных после 01–04. Никаких изменений остатков после ROLLBACK.
BEGIN;
DO $$
DECLARE id int; cnt int;
BEGIN
 SELECT count(*) INTO cnt FROM stock_movements;
 INSERT INTO stock_movements(book_id,user_id,warehouse_id,supplier_id,movement_type,quantity)
 VALUES(2,2,1,1,'IN',20);
 IF (SELECT quantity FROM books WHERE book_id=2)<>28 THEN RAISE EXCEPTION 'Ошибка прихода'; END IF;
 INSERT INTO stock_movements(book_id,user_id,warehouse_id,movement_type,quantity) VALUES(2,2,1,'OUT',5);
 IF (SELECT quantity FROM books WHERE book_id=2)<>23 THEN RAISE EXCEPTION 'Ошибка расхода'; END IF;
 RAISE NOTICE 'SQL-01. Приход и расход: 8 → 28 → 23';
 BEGIN
  INSERT INTO stock_movements(book_id,user_id,warehouse_id,movement_type,quantity) VALUES(2,2,1,'OUT',1000);
  RAISE EXCEPTION 'Проведён недопустимый расход' USING ERRCODE='P0004';
 EXCEPTION WHEN raise_exception THEN RAISE NOTICE 'SQL-02. % (%)',SQLERRM,SQLSTATE; END;
 BEGIN
  UPDATE books SET price=-10 WHERE book_id=1;
  RAISE EXCEPTION 'Цена принята';
 EXCEPTION WHEN check_violation THEN RAISE NOTICE 'SQL-03. Отказ для цены −10 (%)',SQLSTATE; END;
 BEGIN
  INSERT INTO books(isbn,title,author_id,publisher_id,category_id,year_published,price)
  SELECT isbn,'Копия',1,1,1,2020,100 FROM books WHERE book_id=1;
  RAISE EXCEPTION 'ISBN принят';
 EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'SQL-04. Дубликат ISBN (%)',SQLSTATE; END;
 BEGIN
  INSERT INTO stock_movements(book_id,user_id,warehouse_id,movement_type,quantity) VALUES(2,2,2,'OUT',1);
  RAISE EXCEPTION 'Выдача с пустого склада' USING ERRCODE='P0004';
 EXCEPTION WHEN raise_exception THEN RAISE NOTICE 'SQL-05. Склад 2: % (%)',SQLERRM,SQLSTATE; END;
 IF (SELECT quantity FROM books WHERE book_id=2)<>23 OR (SELECT count(*) FROM stock_movements)<>cnt+2
 THEN RAISE EXCEPTION 'Нарушена атомарность'; END IF;
 BEGIN
  INSERT INTO stock_movements(book_id,user_id,warehouse_id,movement_type,quantity) VALUES(2,2,1,'IN',1);
  RAISE EXCEPTION 'Нет поставщика';
 EXCEPTION WHEN check_violation THEN RAISE NOTICE 'SQL-06. Поставка без поставщика (%)',SQLSTATE; END;
 INSERT INTO book_authors VALUES(1,2);
 BEGIN
  INSERT INTO book_authors VALUES(1,2);
  RAISE EXCEPTION 'Соавтор добавлен дважды';
 EXCEPTION WHEN unique_violation THEN RAISE NOTICE 'SQL-07. Повторный соавтор (%)',SQLSTATE; END;
 DELETE FROM book_authors WHERE book_id=1 AND author_id=2;
 id:=place_order(3,2);
 IF (SELECT sum(quantity) FROM order_items WHERE order_id=id)<>4 THEN RAISE EXCEPTION 'Неверный заказ'; END IF;
 RAISE NOTICE 'SQL-08. Заказ издательству «Питер»: 1 + 3 = 4 шт.';
 BEGIN
  PERFORM place_order(3,2);
  RAISE EXCEPTION 'Повторный заказ' USING ERRCODE='P0004';
 EXCEPTION WHEN raise_exception THEN RAISE NOTICE 'SQL-09. %',SQLERRM; END;
 BEGIN
  PERFORM place_order(1,3);
  RAISE EXCEPTION 'Права менеджера' USING ERRCODE='P0004';
 EXCEPTION WHEN raise_exception THEN RAISE NOTICE 'SQL-10. Заказ менеджера: %',SQLERRM; END;
 IF EXISTS(SELECT FROM books b WHERE quantity<>(SELECT coalesce(sum(quantity),0) FROM warehouse_stock WHERE book_id=b.book_id))
 THEN RAISE EXCEPTION 'Расхождение по складам'; END IF;
 RAISE NOTICE 'SQL-11. Суммы по складам совпадают для всех книг';
END $$;
ROLLBACK;
