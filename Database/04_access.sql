SET search_path = public;
RESET client_min_messages;
-- Задайте пароль новой роли интерактивно через \password book_app в psql.
DO $$ BEGIN
 IF NOT EXISTS(SELECT FROM pg_roles WHERE rolname='book_app') THEN
   CREATE ROLE book_app LOGIN;
 END IF;
 EXECUTE format('GRANT CONNECT ON DATABASE %I TO book_app',current_database());
END $$;
GRANT USAGE ON SCHEMA public TO book_app;
GRANT SELECT ON roles,authors,publishers,categories,suppliers,warehouses,books,users,
 stock_movements,warehouse_stock,audit_log,orders,order_items,book_authors,
 v_low_stock,v_discounted_books,v_reorder TO book_app;
GRANT INSERT,UPDATE ON users TO book_app;
GRANT INSERT ON stock_movements,audit_log,orders,order_items TO book_app;
GRANT UPDATE(status) ON orders TO book_app;
GRANT INSERT,DELETE ON book_authors TO book_app;
GRANT INSERT(isbn,title,author_id,publisher_id,category_id,year_published,price,min_quantity,shelf,discount),
 UPDATE(isbn,title,author_id,publisher_id,category_id,year_published,price,min_quantity,shelf,discount),DELETE ON books TO book_app;
GRANT USAGE ON ALL SEQUENCES IN SCHEMA public TO book_app;
