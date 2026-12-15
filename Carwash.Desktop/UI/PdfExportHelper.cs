using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Carwash.Desktop.UI
{
    public static class PdfExportHelper
    {
        public static void ExportGridToPdf(IWin32Window owner, DataGridView grid, string reportTitle, string defaultFileName)
        {
            if (grid.Rows.Count == 0)
            {
                MessageBox.Show(owner, "There is no data to export.", "Export PDF Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Report (*.pdf)|*.pdf",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = $"Save {reportTitle} as PDF"
            };

            if (sfd.ShowDialog(owner) != DialogResult.OK) return;

            try
            {
                WriteGridPdf(sfd.FileName, reportTitle, grid);
                MessageBox.Show(owner, $"Exported {grid.Rows.Count} row(s) to PDF successfully.\n\nSaved to:\n{sfd.FileName}", "PDF Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, $"Failed to export PDF: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void ExportTableToPdf(
            IWin32Window owner,
            string reportTitle,
            string subtitle,
            List<string> headers,
            List<List<string>> rows,
            string defaultFileName)
        {
            if (rows.Count == 0)
            {
                MessageBox.Show(owner, "There is no data to export.", "Export PDF Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "PDF Report (*.pdf)|*.pdf",
                FileName = $"{defaultFileName}_{DateTime.Now:yyyyMMdd_HHmm}.pdf",
                Title = $"Save {reportTitle} as PDF"
            };

            if (sfd.ShowDialog(owner) != DialogResult.OK) return;

            try
            {
                WriteTablePdf(sfd.FileName, reportTitle, subtitle, headers, rows);
                MessageBox.Show(owner, $"Exported {rows.Count} row(s) to PDF successfully.\n\nSaved to:\n{sfd.FileName}", "PDF Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(owner, $"Failed to export PDF: {ex.Message}", "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void ExportWashReceiptPdf(
            IWin32Window owner,
            string companyName,
            string? branchName,
            string bookingCode,
            string customerName,
            string vehicleDetails,
            string servicePackage,
            string detailerName,
            string dateTimeText,
            string amountText,
            string paymentStatus,
            string? paymentMethod = null,
            string? referenceNumber = null,
            decimal? cashTendered = null,
            bool showLoyaltyPoints = true)
        {
            if (!string.Equals(paymentStatus, "Paid", StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(owner, $"Booking {bookingCode} is not yet marked as Paid.\n\nPlease mark the booking as Paid first before printing a customer receipt.", "Receipt Unavailable", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string cleanAmt = amountText.Replace("₱", "").Replace("PHP", "").Replace(",", "").Trim();
            decimal.TryParse(cleanAmt, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal amtVal);
            int earnedPts = amtVal >= 1100m ? 5 : (amtVal >= 700m ? 4 : (amtVal >= 400m ? 3 : 2));

            string title = $"{companyName} - Official Carwash Receipt";
            string subtitle = string.IsNullOrWhiteSpace(branchName) || branchName == "-"
                ? $"Receipt Ref: {bookingCode}  |  Issued: {DateTime.Now:MMM dd, yyyy hh:mm tt}"
                : $"Branch: {branchName}  |  Receipt Ref: {bookingCode}  |  Issued: {DateTime.Now:MMM dd, yyyy hh:mm tt}";

            var headers = new List<string> { "Receipt Field", "Details" };
            var rows = new List<List<string>>
            {
                new() { "Booking Reference", bookingCode },
                new() { "Customer Name", customerName },
                new() { "Vehicle / Plate", string.IsNullOrWhiteSpace(vehicleDetails) ? "-" : vehicleDetails },
                new() { "Service Package", servicePackage },
                new() { "Assigned Detailer", detailerName },
                new() { "Service Date & Time", dateTimeText },
                new() { "Payment Method", string.IsNullOrWhiteSpace(paymentMethod) ? "Cash" : paymentMethod },
                new() { "Payment Status", "PAID" },
                new() { "Total Amount Paid", $"PHP {amtVal:N2}" }
            };

            if (!string.IsNullOrWhiteSpace(referenceNumber))
            {
                rows.Add(new() { "Reference Number", referenceNumber });
            }
            if (cashTendered.HasValue && cashTendered.Value >= amtVal)
            {
                rows.Add(new() { "Cash Tendered", $"PHP {cashTendered.Value:N2}" });
                rows.Add(new() { "Change Due", $"PHP {(cashTendered.Value - amtVal):N2}" });
            }
            if (showLoyaltyPoints)
            {
                rows.Add(new() { "Loyalty Points Earned", $"+{earnedPts} pts (20 pts = PHP 50 OFF)" });
            }

            ExportTableToPdf(owner, title, subtitle, headers, rows, $"Receipt_{bookingCode}");
        }

        public static void WriteGridPdf(string filePath, string reportTitle, DataGridView grid)
        {
            var cols = grid.Columns.Cast<DataGridViewColumn>()
                .Where(c => c.Visible && c is not DataGridViewButtonColumn)
                .OrderBy(c => c.DisplayIndex)
                .ToList();

            var headers = cols.Select(c => CleanText(c.HeaderText)).ToList();
            var rows = new List<List<string>>();
            foreach (DataGridViewRow row in grid.Rows)
            {
                if (row.IsNewRow) continue;
                rows.Add(cols.Select(c => CleanText(row.Cells[c.Index].Value?.ToString() ?? "")).ToList());
            }

            string subtitle = $"Generated on {DateTime.Now:MMM dd, yyyy hh:mm tt}  |  Total Records: {rows.Count}";
            WriteTablePdf(filePath, reportTitle, subtitle, headers, rows);
        }

        public static void WriteTablePdf(
            string filePath,
            string reportTitle,
            string subtitle,
            List<string> headers,
            List<List<string>> rows)
        {
            // Landscape Letter: 792 x 612 pt
            const double pageW = 792.0;
            const double pageH = 612.0;
            const double marginL = 32.0;
            const double marginR = 32.0;
            const double marginB = 34.0;
            double usableW = pageW - marginL - marginR;

            int colCount = Math.Max(1, headers.Count);
            double colW = usableW / colCount;
            double rowH = 20.0;
            double headerH = 22.0;

            var pageStreams = new List<string>();
            int rowIdx = 0;

            do
            {
                var sb = new StringBuilder();

                // Top Burgundy Banner
                sb.AppendLine("0.42 0.09 0.14 rg");
                sb.AppendLine(Fmt($"0 {pageH - 58:F1} {pageW:F1} 58 re f"));
                // Gold accent line under banner
                sb.AppendLine("0.83 0.69 0.22 rg");
                sb.AppendLine(Fmt($"0 {pageH - 61:F1} {pageW:F1} 3 re f"));

                // Banner Title & Subtitle
                sb.AppendLine("1 1 1 rg");
                sb.AppendLine($"BT /F2 15 Tf {Fmt($"{marginL:F1} {pageH - 28:F1}")} Td ({EscapePdf(CleanText(reportTitle))}) Tj ET");
                sb.AppendLine("0.94 0.87 0.89 rg");
                sb.AppendLine($"BT /F1 8.5 Tf {Fmt($"{marginL:F1} {pageH - 46:F1}")} Td ({EscapePdf(CleanText(subtitle))}) Tj ET");

                // Brand right label
                sb.AppendLine("0.96 0.85 0.45 rg");
                sb.AppendLine($"BT /F2 9 Tf {Fmt($"{pageW - marginR - 120:F1} {pageH - 28:F1}")} Td (MYCARWASH CRM) Tj ET");

                double curY = pageH - 78.0;

                // Table Header Row
                sb.AppendLine("0.96 0.92 0.93 rg");
                sb.AppendLine(Fmt($"{marginL:F1} {curY - headerH:F1} {usableW:F1} {headerH:F1} re f"));
                sb.AppendLine("0.85 0.80 0.82 RG 0.5 w");
                sb.AppendLine(Fmt($"{marginL:F1} {curY - headerH:F1} {usableW:F1} {headerH:F1} re S"));

                sb.AppendLine("0.42 0.09 0.14 rg");
                int maxHeaderChars = Math.Max(8, (int)((colW - 8) / 4.8));
                for (int c = 0; c < colCount; c++)
                {
                    double cx = marginL + (c * colW) + 4;
                    string hTxt = Truncate(headers[c], maxHeaderChars);
                    sb.AppendLine($"BT /F2 8 Tf {Fmt($"{cx:F1} {curY - 14.5:F1}")} Td ({EscapePdf(hTxt)}) Tj ET");
                }

                curY -= headerH;

                // Data Rows
                int maxCellChars = Math.Max(8, (int)((colW - 8) / 4.4));
                int rowOnPage = 0;
                while (rowIdx < rows.Count && (curY - rowH) >= marginB + 14)
                {
                    if (rowOnPage % 2 == 1)
                    {
                        sb.AppendLine("0.985 0.98 0.982 rg");
                        sb.AppendLine(Fmt($"{marginL:F1} {curY - rowH:F1} {usableW:F1} {rowH:F1} re f"));
                    }

                    sb.AppendLine("0.90 0.89 0.90 RG 0.4 w");
                    sb.AppendLine(Fmt($"{marginL:F1} {curY - rowH:F1} m {marginL + usableW:F1} {curY - rowH:F1} l S"));

                    sb.AppendLine("0.15 0.17 0.21 rg");
                    var rVals = rows[rowIdx];
                    for (int c = 0; c < colCount; c++)
                    {
                        double cx = marginL + (c * colW) + 4;
                        string cellVal = c < rVals.Count ? rVals[c] : "";
                        string cTxt = Truncate(cellVal, maxCellChars);
                        sb.AppendLine($"BT /F1 7.8 Tf {Fmt($"{cx:F1} {curY - 13.5:F1}")} Td ({EscapePdf(cTxt)}) Tj ET");
                    }

                    curY -= rowH;
                    rowIdx++;
                    rowOnPage++;
                }

                pageStreams.Add(sb.ToString());
            }
            while (rowIdx < rows.Count);

            // Add Page X of Y footer to each page
            int totalPages = pageStreams.Count;
            for (int p = 0; p < totalPages; p++)
            {
                var footer = new StringBuilder();
                footer.AppendLine("0.50 0.52 0.56 rg");
                footer.AppendLine($"BT /F1 8 Tf {Fmt($"{marginL:F1} 16.0")} Td (Mycarwash Services CRM Report) Tj ET");
                footer.AppendLine($"BT /F1 8 Tf {Fmt($"{pageW - marginR - 64:F1} 16.0")} Td (Page {p + 1} of {totalPages}) Tj ET");
                pageStreams[p] += footer.ToString();
            }

            WriteRawPdfDocument(filePath, pageW, pageH, pageStreams);
        }

        private static void WriteRawPdfDocument(string filePath, double pageW, double pageH, List<string> pageStreams)
        {
            // Object numbering:
            // 1: Catalog, 2: Pages, 3: Font F1 (Helvetica), 4: Font F2 (Helvetica-Bold)
            // For each page i: (5 + 2*i) = Page, (6 + 2*i) = Content Stream
            int pageCount = pageStreams.Count;
            var objects = new List<byte[]>();

            objects.Add(Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"));

            var kids = string.Join(" ", Enumerable.Range(0, pageCount).Select(i => $"{5 + 2 * i} 0 R"));
            objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [ {kids} ] /Count {pageCount} >>"));

            objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));
            objects.Add(Encoding.ASCII.GetBytes("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold >>"));

            for (int i = 0; i < pageCount; i++)
            {
                int contentObjId = 6 + 2 * i;
                objects.Add(Encoding.ASCII.GetBytes(
                    Fmt($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {pageW:F0} {pageH:F0}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjId} 0 R >>")));

                byte[] streamBytes = Encoding.ASCII.GetBytes(pageStreams[i]);
                var msObj = new MemoryStream();
                byte[] header = Encoding.ASCII.GetBytes($"<< /Length {streamBytes.Length} >>\nstream\n");
                byte[] tail = Encoding.ASCII.GetBytes("\nendstream");
                msObj.Write(header, 0, header.Length);
                msObj.Write(streamBytes, 0, streamBytes.Length);
                msObj.Write(tail, 0, tail.Length);
                objects.Add(msObj.ToArray());
            }

            using var fs = new FileStream(filePath, FileMode.Create, FileAccess.Write);
            void WriteAscii(string s)
            {
                var b = Encoding.ASCII.GetBytes(s);
                fs.Write(b, 0, b.Length);
            }

            WriteAscii("%PDF-1.4\n%\xE2\xE3\xCF\xD3\n");
            var offsets = new List<long> { 0 };
            for (int i = 0; i < objects.Count; i++)
            {
                offsets.Add(fs.Position);
                WriteAscii($"{i + 1} 0 obj\n");
                fs.Write(objects[i], 0, objects[i].Length);
                WriteAscii("\nendobj\n");
            }

            long xrefPos = fs.Position;
            WriteAscii($"xref\n0 {objects.Count + 1}\n");
            WriteAscii("0000000000 65535 f \n");
            for (int i = 1; i <= objects.Count; i++)
            {
                WriteAscii($"{offsets[i]:D10} 00000 n \n");
            }

            WriteAscii($"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        }

        private static string CleanText(string? raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = raw
                .Replace("\r\n", " ")
                .Replace("\n", " ")
                .Replace("\r", " ")
                .Replace("₱", "PHP ")
                .Replace("★", "*")
                .Replace("•", "-")
                .Replace("–", "-")
                .Replace("—", "-")
                .Replace("✓", "OK")
                .Replace("⚡", "")
                .Replace("⬇", "");

            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                if (ch >= 32 && ch <= 126) sb.Append(ch);
            }
            return sb.ToString().Trim();
        }

        private static string Truncate(string s, int maxLen)
        {
            if (string.IsNullOrEmpty(s) || s.Length <= maxLen) return s;
            return maxLen > 3 ? s.Substring(0, maxLen - 3) + "..." : s.Substring(0, maxLen);
        }

        private static string EscapePdf(string s)
            => s.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

        private static string Fmt(FormattableString fs)
            => fs.ToString(CultureInfo.InvariantCulture);
    }
}
