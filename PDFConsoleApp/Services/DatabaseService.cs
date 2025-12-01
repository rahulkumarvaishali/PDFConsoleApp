using System.Data.SQLite;
using AutomatedHTSCheckerApp.Models;
using System.Data;

namespace AutomatedHTSCheckerApp.Services
{
    public class DatabaseService
    {
        private readonly string _connectionString;

        public DatabaseService(string dbPath = "HtsAudit.db")
        {
            _connectionString = $"Data Source={dbPath};Version=3;";
            InitializeDatabase();
        }

        private void InitializeDatabase()
        {
            using var connection = new SQLiteConnection(_connectionString);
            connection.Open();

            // Create HTS Codes table (from Olivia's Excel)
            var createHtsTable = @"
                CREATE TABLE IF NOT EXISTS HtsCodes (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    Sku TEXT NOT NULL UNIQUE,
                    HtsCode TEXT NOT NULL,
                    Description TEXT,
                    CreatedDate DATETIME DEFAULT CURRENT_TIMESTAMP
                );";

            // Create PDF Forms table
            var createPdfTable = @"
                CREATE TABLE IF NOT EXISTS PdfForms7501 (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    FileName TEXT NOT NULL,
                    FilePath TEXT NOT NULL,
                    ContainerNumber TEXT,
                    EntryNumber TEXT,
                    UploadDate DATETIME DEFAULT CURRENT_TIMESTAMP,
                    ProcessedDate DATETIME
                );";

            // Create Line Items table
            var createLineItemsTable = @"
                CREATE TABLE IF NOT EXISTS Form7501LineItems (
                    Id INTEGER PRIMARY KEY AUTOINCREMENT,
                    PdfForm7501Id INTEGER NOT NULL,
                    LineNumber INTEGER NOT NULL,
                    Sku TEXT NOT NULL,
                    HtsCode TEXT NOT NULL,
                    Description TEXT,
                    DutyRate DECIMAL(10,2),
                    FOREIGN KEY (PdfForm7501Id) REFERENCES PdfForms7501(Id)
                );";

            using (var command = new SQLiteCommand(createHtsTable, connection))
            {
                command.ExecuteNonQuery();
            }

            using (var command = new SQLiteCommand(createPdfTable, connection))
            {
                command.ExecuteNonQuery();
            }

            using (var command = new SQLiteCommand(createLineItemsTable, connection))
            {
                command.ExecuteNonQuery();
            }
        }

        public void UpsertHtsCode(string sku, string htsCode, string? description = null)
        {
            using var connection = new SQLiteConnection(_connectionString);
            connection.Open();

            var sql = @"
                INSERT INTO HtsCodes (Sku, HtsCode, Description)
                VALUES (@sku, @htsCode, @description)
                ON CONFLICT(Sku) DO UPDATE SET
                    HtsCode = @htsCode,
                    Description = @description,
                    CreatedDate = CURRENT_TIMESTAMP;";

            using var command = new SQLiteCommand(sql, connection);
            command.Parameters.AddWithValue("@sku", sku);
            command.Parameters.AddWithValue("@htsCode", htsCode);
            command.Parameters.AddWithValue("@description", description ?? (object)DBNull.Value);
            command.ExecuteNonQuery();
        }

        public string? GetCorrectHtsCode(string sku)
        {
            using var connection = new SQLiteConnection(_connectionString);
            connection.Open();

            var sql = "SELECT HtsCode FROM HtsCodes WHERE Sku = @sku";
            using var command = new SQLiteCommand(sql, connection);
            command.Parameters.AddWithValue("@sku", sku);

            var result = command.ExecuteScalar();
            return result?.ToString();
        }

        public int SavePdfForm(PdfForm7501 form)
        {
            using var connection = new SQLiteConnection(_connectionString);
            connection.Open();

            var sql = @"
                INSERT INTO PdfForms7501 (FileName, FilePath, ContainerNumber, EntryNumber, UploadDate)
                VALUES (@fileName, @filePath, @containerNumber, @entryNumber, @uploadDate);
                SELECT last_insert_rowid();";

            using var command = new SQLiteCommand(sql, connection);
            command.Parameters.AddWithValue("@fileName", form.FileName);
            command.Parameters.AddWithValue("@filePath", form.FilePath);
            command.Parameters.AddWithValue("@containerNumber", form.ContainerNumber ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@entryNumber", form.EntryNumber ?? (object)DBNull.Value);
            command.Parameters.AddWithValue("@uploadDate", form.UploadDate);

            var formId = Convert.ToInt32(command.ExecuteScalar());

            // Save line items
            foreach (var item in form.LineItems)
            {
                var itemSql = @"
                    INSERT INTO Form7501LineItems (PdfForm7501Id, LineNumber, Sku, HtsCode, Description, DutyRate)
                    VALUES (@formId, @lineNumber, @sku, @htsCode, @description, @dutyRate);";

                using var itemCommand = new SQLiteCommand(itemSql, connection);
                itemCommand.Parameters.AddWithValue("@formId", formId);
                itemCommand.Parameters.AddWithValue("@lineNumber", item.LineNumber);
                itemCommand.Parameters.AddWithValue("@sku", item.Sku);
                itemCommand.Parameters.AddWithValue("@htsCode", item.HtsCode);
                itemCommand.Parameters.AddWithValue("@description", item.Description ?? (object)DBNull.Value);
                itemCommand.Parameters.AddWithValue("@dutyRate", item.DutyRate ?? (object)DBNull.Value);
                itemCommand.ExecuteNonQuery();
            }

            // Mark as processed
            var updateSql = "UPDATE PdfForms7501 SET ProcessedDate = CURRENT_TIMESTAMP WHERE Id = @id";
            using var updateCommand = new SQLiteCommand(updateSql, connection);
            updateCommand.Parameters.AddWithValue("@id", formId);
            updateCommand.ExecuteNonQuery();

            return formId;
        }

        public List<HtsMismatch> GetHtsMismatches(int pdfFormId)
        {
            var mismatches = new List<HtsMismatch>();

            using var connection = new SQLiteConnection(_connectionString);
            connection.Open();

            var sql = @"
                SELECT 
                    li.Sku,
                    li.Description,
                    li.HtsCode as HtsCodeFromPdf,
                    hc.HtsCode as CorrectHtsCode,
                    pf.ContainerNumber,
                    pf.EntryNumber,
                    pf.FileName
                FROM Form7501LineItems li
                INNER JOIN PdfForms7501 pf ON li.PdfForm7501Id = pf.Id
                LEFT JOIN HtsCodes hc ON li.Sku = hc.Sku
                WHERE li.PdfForm7501Id = @pdfFormId
                    AND (hc.HtsCode IS NULL OR li.HtsCode != hc.HtsCode);";

            using var command = new SQLiteCommand(sql, connection);
            command.Parameters.AddWithValue("@pdfFormId", pdfFormId);

            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                mismatches.Add(new HtsMismatch
                {
                    Sku = reader.GetString("Sku"),
                    Description = reader.IsDBNull("Description") ? null : reader.GetString("Description"),
                    HtsCodeFromPdf = reader.GetString("HtsCodeFromPdf"),
                    CorrectHtsCode = reader.IsDBNull("CorrectHtsCode") ? "NOT FOUND IN DATABASE" : reader.GetString("CorrectHtsCode"),
                    ContainerNumber = reader.IsDBNull("ContainerNumber") ? null : reader.GetString("ContainerNumber"),
                    EntryNumber = reader.IsDBNull("EntryNumber") ? null : reader.GetString("EntryNumber"),
                    FileName = reader.GetString("FileName")
                });
            }

            return mismatches;
        }
    }
}

