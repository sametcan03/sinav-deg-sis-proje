-- 7.6 KVKK / bilgi güvenliği: uygulamanın kısıtlı veritabanı kullanıcısı.
-- Tablolar şema sahibi hesaba (ör. sds_owner) aittir; migration yalnız o hesapla çalışır
-- (ConnectionStrings:Migrations). Uygulama (ConnectionStrings:Default) aşağıdaki sds_app hesabıyla bağlanır:
--   * yalnız veri okuma/yazma (SELECT, INSERT, UPDATE, DELETE); tablo oluşturma, silme, değiştirme (DDL) yok
--   * denetim kayıtları yalnız eklenir ve okunur (UPDATE/DELETE/TRUNCATE yetkisi yok; ayrıca tetikleyiciyle engelli)
--   * veritabanı oluşturma ve rol yönetimi yok
-- Kullanım (yönetici olarak):  psql -d sds -v owner=sds_owner -v app_password="'güçlü-şifre'" -f scripts/kisitli-kullanici.sql
-- Not: şifreyi komut geçmişinde bırakmamak için PGPASSWORD yerine .pgpass ya da kurum gizli anahtar deposu kullanılmalı.

\set ON_ERROR_STOP on
DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'sds_app') THEN
    CREATE ROLE sds_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT;
  END IF;
END $$;
ALTER ROLE sds_app PASSWORD :app_password;

REVOKE ALL ON SCHEMA public FROM PUBLIC;
GRANT CONNECT ON DATABASE sds TO sds_app;
GRANT USAGE ON SCHEMA public TO sds_app;
REVOKE CREATE ON SCHEMA public FROM sds_app;

GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA public TO sds_app;
GRANT USAGE, SELECT ON ALL SEQUENCES IN SCHEMA public TO sds_app;
-- Migration geçmişi yalnız okunur; denetim kayıtları yalnız eklenir.
REVOKE INSERT, UPDATE, DELETE ON "__EFMigrationsHistory" FROM sds_app;
REVOKE UPDATE, DELETE, TRUNCATE ON denetim_kayitlari FROM sds_app;

-- Sonradan migration'la eklenen tablolar için (sahip hesap migration çalıştırdıkça geçerli).
ALTER DEFAULT PRIVILEGES FOR ROLE :"owner" IN SCHEMA public GRANT SELECT, INSERT, UPDATE, DELETE ON TABLES TO sds_app;
ALTER DEFAULT PRIVILEGES FOR ROLE :"owner" IN SCHEMA public GRANT USAGE, SELECT ON SEQUENCES TO sds_app;
