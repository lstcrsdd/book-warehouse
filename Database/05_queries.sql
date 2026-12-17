SELECT b.title, a.full_name AS author, c.name AS category,
       b.price, b.quantity
FROM books b
JOIN authors a ON a.author_id = b.author_id
JOIN categories c ON c.category_id = b.category_id
ORDER BY b.title;

SELECT c.name, COUNT(*) AS titles, SUM(b.quantity) AS copies
FROM books b JOIN categories c ON c.category_id = b.category_id
GROUP BY c.name
ORDER BY copies DESC;

SELECT SUM(price * quantity) AS stock_value
FROM books;

SELECT title, isbn FROM books
WHERE title ILIKE '%остров%';

SELECT * FROM v_low_stock;

SELECT * FROM v_discounted_books;

SELECT COUNT(*) AS titles, SUM(quantity) AS copies,
       SUM(price * quantity) AS stock_value,
       SUM(ROUND(price * (1 - discount / 100), 2) * quantity) AS discounted_value,
       COUNT(*) FILTER (WHERE quantity <= min_quantity) AS low_stock
FROM books;

SELECT p.name AS publisher, r.title, r.quantity, r.min_quantity, r.needed
FROM v_reorder r JOIN publishers p USING (publisher_id)
WHERE r.needed > 0 ORDER BY r.needed DESC, r.book_id;

SELECT w.name AS warehouse, COUNT(*) AS titles, SUM(s.quantity) AS copies
FROM warehouse_stock s JOIN warehouses w USING (warehouse_id)
WHERE s.quantity > 0 GROUP BY w.name ORDER BY copies DESC;

SELECT b.title, b.quantity AS catalog, SUM(s.quantity) AS actual
FROM books b LEFT JOIN warehouse_stock s USING (book_id)
GROUP BY b.book_id HAVING b.quantity <> COALESCE(SUM(s.quantity), 0);

SELECT table_name AS object_name, table_type AS object_type
FROM information_schema.tables WHERE table_schema = 'public'
ORDER BY table_type, table_name;
