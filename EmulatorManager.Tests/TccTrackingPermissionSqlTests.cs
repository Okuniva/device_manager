// using FluentAssertions;
// using Microsoft.Data.Sqlite;
//
// namespace EmulatorManager.Tests;
//
// /// <summary>
// /// Reproduces and verifies the fix for:
// /// "table access has 17 columns but 13 values were supplied"
// /// when granting ATT tracking permission via direct TCC.db insert.
// ///
// /// Newer iOS simulator runtimes (iOS 17+) added 4 columns to the access table:
// ///   pid, pid_version, boot_uuid, last_reminded
// /// The original SQL only supplied 13 values for a 17-column table.
// /// </summary>
// public class TccTrackingPermissionSqlTests
// {
//     // Schema copied verbatim from a real iOS 18 simulator TCC.db
//     private const string CreateTableSql = """
//         CREATE TABLE access (
//             service        TEXT        NOT NULL,
//             client         TEXT        NOT NULL,
//             client_type    INTEGER     NOT NULL,
//             auth_value     INTEGER     NOT NULL,
//             auth_reason    INTEGER     NOT NULL,
//             auth_version   INTEGER     NOT NULL,
//             csreq          BLOB,
//             policy_id      INTEGER,
//             indirect_object_identifier_type    INTEGER,
//             indirect_object_identifier         TEXT NOT NULL DEFAULT 'UNUSED',
//             indirect_object_code_identity      BLOB,
//             flags          INTEGER,
//             last_modified  INTEGER     NOT NULL DEFAULT (CAST(strftime('%s','now') AS INTEGER)),
//             pid            INTEGER,
//             pid_version    INTEGER,
//             boot_uuid      TEXT NOT NULL DEFAULT 'UNUSED',
//             last_reminded  INTEGER     NOT NULL DEFAULT (CAST(strftime('%s','now') AS INTEGER)),
//             PRIMARY KEY (service, client, client_type, indirect_object_identifier)
//         )
//         """;
//
//     private const string BundleId = "com.example.app";
//     private const long Timestamp = 1741996800L;
//
//     // The original (broken) SQL from SimulatorService.GrantPermissions — 13 values only
//     private static string BrokenSql =>
//         $"REPLACE INTO access VALUES ('kTCCServiceUserTracking', '{BundleId}', 0, 2, 4, 1, null, null, 0, 'UNUSED', null, 0, {Timestamp});";
//
//     // The fixed SQL — all 17 values supplied
//     private static string FixedSql =>
//         $"REPLACE INTO access VALUES ('kTCCServiceUserTracking', '{BundleId}', 0, 2, 4, 1, null, null, 0, 'UNUSED', null, 0, {Timestamp}, null, null, 'UNUSED', {Timestamp});";
//
//     [Fact]
//     public void BrokenSql_With17ColumnTable_ThrowsColumnCountMismatch()
//     {
//         using var conn = OpenInMemoryWithTable();
//
//         using var cmd = conn.CreateCommand();
//         cmd.CommandText = BrokenSql;
//
//         var act = () => cmd.ExecuteNonQuery();
//
//         act.Should().Throw<SqliteException>()
//             .WithMessage("*17 columns*13 values*");
//     }
//
//     [Fact]
//     public void FixedSql_With17ColumnTable_Succeeds()
//     {
//         using var conn = OpenInMemoryWithTable();
//
//         using var cmd = conn.CreateCommand();
//         cmd.CommandText = FixedSql;
//
//         var act = () => cmd.ExecuteNonQuery();
//
//         act.Should().NotThrow();
//     }
//
//     [Fact]
//     public void FixedSql_InsertsCorrectValues()
//     {
//         using var conn = OpenInMemoryWithTable();
//
//         using var insert = conn.CreateCommand();
//         insert.CommandText = FixedSql;
//         insert.ExecuteNonQuery();
//
//         using var select = conn.CreateCommand();
//         select.CommandText = "SELECT service, client, auth_value, boot_uuid, last_reminded FROM access WHERE service = 'kTCCServiceUserTracking'";
//         using var reader = select.ExecuteReader();
//
//         reader.Read().Should().BeTrue();
//         reader.GetString(0).Should().Be("kTCCServiceUserTracking");
//         reader.GetString(1).Should().Be(BundleId);
//         reader.GetInt32(2).Should().Be(2);           // auth_value = authorized
//         reader.GetString(3).Should().Be("UNUSED");   // boot_uuid default
//         reader.GetInt64(4).Should().Be(Timestamp);   // last_reminded
//     }
//
//     private static SqliteConnection OpenInMemoryWithTable()
//     {
//         var conn = new SqliteConnection("Data Source=:memory:");
//         conn.Open();
//         using var cmd = conn.CreateCommand();
//         cmd.CommandText = CreateTableSql;
//         cmd.ExecuteNonQuery();
//         return conn;
//     }
// }
