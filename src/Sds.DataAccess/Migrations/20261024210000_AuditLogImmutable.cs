using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sds.DataAccess.Migrations
{
    /// <summary>
    /// audit_logs tablosunu veritabanı seviyesinde değiştirilemez yapar:
    /// UPDATE, DELETE ve TRUNCATE tetikleyici (trigger) ile engellenir. Yalnızca INSERT çalışır.
    /// </summary>
    [DbContext(typeof(UygulamaDbBaglami))]
    [Migration("20261024210000_AuditLogImmutable")]
    public partial class AuditLogImmutable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION audit_logs_block_changes() RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'audit_logs tablosu değiştirilemez ve silinemez (işlem: %)', TG_OP
                        USING ERRCODE = 'insufficient_privilege';
                END;
                $$ LANGUAGE plpgsql;
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_logs_immutable
                    BEFORE UPDATE OR DELETE ON audit_logs
                    FOR EACH ROW EXECUTE FUNCTION audit_logs_block_changes();
                """);

            migrationBuilder.Sql("""
                CREATE TRIGGER trg_audit_logs_no_truncate
                    BEFORE TRUNCATE ON audit_logs
                    FOR EACH STATEMENT EXECUTE FUNCTION audit_logs_block_changes();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_audit_logs_no_truncate ON audit_logs;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_audit_logs_immutable ON audit_logs;");
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS audit_logs_block_changes();");
        }
    }
}
