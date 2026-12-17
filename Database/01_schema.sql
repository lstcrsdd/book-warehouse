BEGIN;
CREATE TABLE roles(role_id serial PRIMARY KEY, role_name varchar(30) UNIQUE NOT NULL);
CREATE TABLE authors(author_id serial PRIMARY KEY, full_name varchar(100) UNIQUE NOT NULL, country varchar(50));
CREATE TABLE publishers(publisher_id serial PRIMARY KEY, name varchar(100) UNIQUE NOT NULL, city varchar(50));
CREATE TABLE categories(category_id serial PRIMARY KEY, name varchar(50) UNIQUE NOT NULL, description text);
CREATE TABLE suppliers(supplier_id serial PRIMARY KEY, name varchar(100) UNIQUE NOT NULL);
CREATE TABLE warehouses(warehouse_id serial PRIMARY KEY, name varchar(100) UNIQUE NOT NULL);
CREATE TABLE users (
 user_id serial PRIMARY KEY, login varchar(30) UNIQUE NOT NULL CHECK(btrim(login)<>''),
 password_hash char(64) NOT NULL CHECK(password_hash ~ '^[0-9a-f]{64}$'),
 full_name varchar(100) NOT NULL, role_id int NOT NULL REFERENCES roles,
 is_active boolean NOT NULL DEFAULT true
);
CREATE TABLE audit_log (
 audit_id bigserial PRIMARY KEY, login text NOT NULL, success boolean NOT NULL,
 attempted_at timestamptz NOT NULL DEFAULT clock_timestamp()
);
CREATE TABLE books (
 book_id serial PRIMARY KEY, isbn varchar(20) UNIQUE NOT NULL CHECK(btrim(isbn)<>''),
 title varchar(200) NOT NULL CHECK(btrim(title)<>''),
 author_id int NOT NULL REFERENCES authors, publisher_id int NOT NULL REFERENCES publishers,
 category_id int NOT NULL REFERENCES categories, year_published int NOT NULL CHECK(year_published BETWEEN 1450 AND 2100),
 price numeric(10,2) NOT NULL CHECK(price>0), quantity int NOT NULL DEFAULT 0 CHECK(quantity>=0),
 min_quantity int NOT NULL DEFAULT 5 CHECK(min_quantity>=0), shelf varchar(20),
 discount numeric(5,2) NOT NULL DEFAULT 0 CHECK(discount BETWEEN 0 AND 100)
);
-- В таблице связи хранятся дополнительные авторы. Первый автор указан в books.
CREATE TABLE book_authors (
 book_id int REFERENCES books ON DELETE CASCADE, author_id int REFERENCES authors,
 PRIMARY KEY(book_id,author_id)
);
CREATE TABLE warehouse_stock (
 warehouse_id int REFERENCES warehouses, book_id int REFERENCES books,
 quantity int NOT NULL CHECK(quantity>=0), PRIMARY KEY(warehouse_id,book_id)
);
CREATE TABLE stock_movements (
 movement_id serial PRIMARY KEY, book_id int NOT NULL REFERENCES books,
 user_id int NOT NULL REFERENCES users, warehouse_id int NOT NULL REFERENCES warehouses,
 supplier_id int REFERENCES suppliers, movement_type varchar(10) NOT NULL CHECK(movement_type IN ('IN','OUT','WRITE_OFF')),
 quantity int NOT NULL CHECK(quantity>0), movement_date timestamp NOT NULL DEFAULT now(),
 comment varchar(200), CHECK ((movement_type='IN')=(supplier_id IS NOT NULL))
);
CREATE TABLE orders (
 order_id serial PRIMARY KEY, publisher_id int NOT NULL REFERENCES publishers,
 user_id int NOT NULL REFERENCES users, ordered_at timestamptz NOT NULL DEFAULT now(),
 status varchar(12) NOT NULL DEFAULT 'OPEN' CHECK(status IN ('OPEN','CANCELLED','CLOSED'))
);
CREATE TABLE order_items (
 order_id int REFERENCES orders ON DELETE CASCADE, book_id int REFERENCES books,
 quantity int NOT NULL CHECK(quantity>0), PRIMARY KEY(order_id,book_id)
);
CREATE INDEX idx_books_title ON books(title);
CREATE INDEX idx_books_category ON books(category_id);
CREATE INDEX idx_movements_book ON stock_movements(book_id,movement_date DESC);
CREATE INDEX idx_order_items_book ON order_items(book_id);
COMMIT;
