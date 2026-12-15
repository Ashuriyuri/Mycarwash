using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Carwash.Desktop.UI
{
    public static class CsvExportHelper
    {
        public static void ExportGridToCsv(IWin32Window owner, DataGridView grid, string defaultFileName)
        {
            if (grid.Rows.Count == 0)
            {
                MessageBox.Show(owner, "There is no data to export.", "Export PDF", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Report (*.pdf)|*.pdf|CSV Spreadsheet (*.csv)|*.csv",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = "Export Report (PDF or CSV)"
            };

            if (sfd.ShowDialog(owner) != DialogResult.OK) return;

            try
            {
                if (sfd.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    string title = defaultFileName.Replace("_", " ").Trim();
                    PdfExportHelper.WriteGridPdf(sfd.FileName, string.IsNullOrWhiteSpace(title) ? "Carwash CRM Report" : title, grid);
                    MessageBox.Show(owner, $"Exported {grid.Rows.Count} row(s) to PDF successfully.\n\nSaved to:\n{sfd.FileName}", "PDF Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                var cols = grid.Columns.Cast<DataGridViewColumn>()
                    .Where(c => c.Visible && c is not DataGridViewButtonColumn)
                    .OrderBy(c => c.DisplayIndex)
                    .ToList();

                var sb = new StringBuilder();
                sb.AppendLine(string.Join(",", cols.Select(c => EscapeCsv(c.HeaderText))));

                foreach (DataGridViewRow row in grid.Rows)
                {
                    if (row.IsNewRow) continue;
                    var vals = cols.Select(c => EscapeCsv(row.Cells[c.Index].Value?.ToString() ?? ""));
                    sb.AppendLine(string.Join(",", vals));
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show(owner, $"Exported {grid.Rows.Count} row(s) successfully!\n\nSaved to:\n{sfd.FileName}", "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, $"Failed to export report: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static string EscapeCsv(string value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
            {
                return "\"" + value.Replace("\"", "\"\"") + "\"";
            }
            return value;
        }
    }
}
