using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Grade;

internal sealed record ComponentGradeDocumentModel(
    string SheetCode,
    ComponentGradeSheetStatus Status,
    int ConfirmationVersion,
    string InstitutionName,
    string AcademicYearName,
    string SemesterName,
    string FacultyName,
    string SubjectCode,
    string SubjectName,
    string CourseOfferingCode,
    string ClassCode,
    string ClassName,
    ClassType ClassType,
    bool HasPractice,
    string MainLecturerName,
    IReadOnlyList<string> SupportingLecturerNames,
    string? FacultyConfirmedByFullName,
    DateTimeOffset? FacultyConfirmedAt,
    IReadOnlyList<ComponentGradeDocumentRowModel> Rows);

internal sealed record ComponentGradeDocumentRowModel(
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    string SnapshotClassCode,
    decimal? RegularScore,
    decimal? PracticeScore,
    decimal? MidtermScore,
    decimal? RoundedBp,
    bool? IsBpEligible,
    bool IsFacultyConfirmed,
    bool IsUnlockedForCorrection,
    string? EntryNote);

internal sealed record ParsedExcelGradeRow(
    Guid GradeEntryId,
    string StudentCode,
    decimal? RegularScore,
    decimal? PracticeScore,
    decimal? MidtermScore,
    string? EntryNote);

/// <summary>
/// In-memory Excel (.xlsx via ClosedXML) Template Generator, Importer &amp; Exporter, plus Landscape PDF (%PDF-1.4) Exporter
/// for Slice 4 Component Grade Sheets (SRS Section 6, FR-GR-001..012, DEC-ADR-015, DEC-ADR-019 #2).
/// </summary>
internal static class ComponentGradeExcelAndPdfCodec
{
    private const int TemplateHeaderRowIndex = 7;

    public static byte[] BuildImportTemplateWorkbook(
        ComponentGradeDocumentModel doc,
        DateTimeOffset generatedAt)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("NhapDiemThanhPhan");

        ws.Cell(1, 1).Value = doc.InstitutionName;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;

        ws.Cell(2, 1).Value = $"TỆP MẪU NHẬP ĐIỂM THÀNH PHẦN – {doc.SubjectCode} – {doc.SubjectName}";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 13;
        ws.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#0E2446");

        ws.Cell(3, 1).Value = $"Lớp học phần: {doc.CourseOfferingCode} | Lớp: {doc.ClassCode} ({doc.ClassName}) | Học kỳ: {doc.SemesterName}";
        ws.Cell(4, 1).Value = doc.HasPractice
            ? "Chế độ môn học: CÓ THỰC HÀNH (Công thức BP = (KTTX + TH + 2 * GHP) / 4, làm tròn bậc 0,5)"
            : "Chế độ môn học: KHÔNG CÓ THỰC HÀNH (Công thức BP = (KTTX + 2 * GHP) / 3, làm tròn bậc 0,5)";
        ws.Cell(4, 1).Style.Font.Bold = true;

        ws.Cell(5, 1).Value =
            $"Hướng dẫn bắt buộc: Chỉ nhập điểm từ 0,0 đến 10,0 theo đúng bậc 0,5 (ví dụ: 0; 0,5; 1,0 ... 8,5; 10). Để trống ô nếu chưa chấm điểm (TUYỆT ĐỐI không điền 0 cho học viên chưa có điểm). Kết xuất lúc: {BusinessTime.FormatDateTime(generatedAt)}";
        ws.Cell(5, 1).Style.Font.FontColor = XLColor.FromHtml("#B42318");

        var headers = doc.HasPractice
            ? new[] { "STT", "Mã học viên", "Họ và tên", "Lớp", "Điểm KTTX", "Điểm TH", "Điểm GHP", "Ghi chú" }
            : new[] { "STT", "Mã học viên", "Họ và tên", "Lớp", "Điểm KTTX", "Điểm GHP", "Ghi chú" };

        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(TemplateHeaderRowIndex, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B365D");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int rowIdx = TemplateHeaderRowIndex + 1;
        foreach (var r in doc.Rows)
        {
            ws.Cell(rowIdx, 1).Value = r.RosterOrderNumber;
            ws.Cell(rowIdx, 2).Value = r.StudentCode;
            ws.Cell(rowIdx, 3).Value = r.StudentFullName;
            ws.Cell(rowIdx, 4).Value = r.SnapshotClassCode;

            if (r.RegularScore.HasValue)
            {
                ws.Cell(rowIdx, 5).Value = r.RegularScore.Value;
            }

            if (doc.HasPractice)
            {
                if (r.PracticeScore.HasValue)
                {
                    ws.Cell(rowIdx, 6).Value = r.PracticeScore.Value;
                }

                if (r.MidtermScore.HasValue)
                {
                    ws.Cell(rowIdx, 7).Value = r.MidtermScore.Value;
                }

                ws.Cell(rowIdx, 8).Value = r.EntryNote ?? string.Empty;
            }
            else
            {
                if (r.MidtermScore.HasValue)
                {
                    ws.Cell(rowIdx, 6).Value = r.MidtermScore.Value;
                }

                ws.Cell(rowIdx, 7).Value = r.EntryNote ?? string.Empty;
            }

            for (int c = 1; c <= headers.Length; c++)
            {
                ws.Cell(rowIdx, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            rowIdx++;
        }

        ws.Columns().AdjustToContents(TemplateHeaderRowIndex, Math.Max(TemplateHeaderRowIndex, rowIdx - 1), 10, 46);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public static IReadOnlyList<ParsedExcelGradeRow> ParseImportWorkbook(
        byte[] excelBytes,
        bool hasPractice,
        ComponentGradeSheetStatus sheetStatus,
        IReadOnlyDictionary<string, GradeEntry> activeEntriesByStudentCode)
    {
        using var ms = new MemoryStream(excelBytes, writable: false);
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(ms);
        }
        catch (Exception)
        {
            throw new DomainException(
                "GRADE_EXCEL_CORRUPTED",
                "Không thể đọc tệp Excel tải lên. Vui lòng sử dụng đúng tệp mẫu định dạng .xlsx được tải từ hệ thống.");
        }

        using (workbook)
        {
            var ws = workbook.Worksheets.FirstOrDefault()
                     ?? throw new DomainException("GRADE_EXCEL_EMPTY", "Tệp Excel không có trang bảng tính nào.");

            int lastUsedRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            int headerRow = DetectHeaderRow(ws, lastUsedRow);
            if (headerRow <= 0)
            {
                throw new DomainException(
                    "GRADE_EXCEL_HEADER_NOT_FOUND",
                    "Không tìm thấy dòng tiêu đề cột ('Mã học viên', 'Điểm KTTX'...) trong tệp Excel. Vui lòng tải tệp mẫu chuẩn từ hệ thống.");
            }

            int colStudentCode = FindColumnByKeywords(ws, headerRow, ["mã học viên", "ma hoc vien", "mã hv", "studentcode"]);
            int colKttx = FindColumnByKeywords(ws, headerRow, ["điểm kttx", "diem kttx", "kttx"]);
            int colTh = FindColumnByKeywords(ws, headerRow, ["điểm th", "diem th", "thực hành", "thuc hanh"]);
            int colGhp = FindColumnByKeywords(ws, headerRow, ["điểm ghp", "diem ghp", "ghp", "giữa học phần"]);
            int colNote = FindColumnByKeywords(ws, headerRow, ["ghi chú", "ghi chu", "note"]);

            if (colStudentCode <= 0 || colKttx <= 0 || colGhp <= 0 || (hasPractice && colTh <= 0))
            {
                var expectedCols = hasPractice
                    ? "'Mã học viên', 'Điểm KTTX', 'Điểm TH', 'Điểm GHP'"
                    : "'Mã học viên', 'Điểm KTTX', 'Điểm GHP'";
                throw new DomainException(
                    "GRADE_EXCEL_MISSING_COLUMNS",
                    $"Tệp Excel thiếu các cột bắt buộc ({expectedCols}). Vui lòng kiểm tra lại đúng chế độ môn học.");
            }

            if (!hasPractice && colTh > 0)
            {
                throw new DomainException(
                    "GRADE_EXCEL_UNEXPECTED_TH_COLUMN",
                    "Lớp học phần này không có điểm Thực hành (TH), nhưng tệp Excel tải lên lại chứa cột Điểm TH. Vui lòng dùng đúng tệp mẫu của lớp học phần.");
            }

            var errors = new List<string>();
            var seenCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var parsedRows = new List<ParsedExcelGradeRow>();

            for (int r = headerRow + 1; r <= lastUsedRow; r++)
            {
                var rawCode = ws.Cell(r, colStudentCode).GetFormattedString().Trim();
                var rawKttx = ws.Cell(r, colKttx).GetFormattedString().Trim();
                var rawTh = hasPractice ? ws.Cell(r, colTh).GetFormattedString().Trim() : string.Empty;
                var rawGhp = ws.Cell(r, colGhp).GetFormattedString().Trim();
                var rawNote = colNote > 0 ? ws.Cell(r, colNote).GetFormattedString().Trim() : null;

                if (string.IsNullOrWhiteSpace(rawCode)
                    && string.IsNullOrWhiteSpace(rawKttx)
                    && string.IsNullOrWhiteSpace(rawTh)
                    && string.IsNullOrWhiteSpace(rawGhp))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(rawCode))
                {
                    errors.Add($"Dòng {r}: Thiếu Mã học viên.");
                    continue;
                }

                if (!seenCodes.Add(rawCode))
                {
                    errors.Add($"Dòng {r}: Mã học viên '{rawCode}' xuất hiện trùng lặp trong tệp Excel.");
                    continue;
                }

                if (!activeEntriesByStudentCode.TryGetValue(rawCode, out var entry))
                {
                    errors.Add($"Dòng {r}: Mã học viên '{rawCode}' không thuộc danh sách đang học của Lớp học phần này.");
                    continue;
                }

                bool rowFailed = false;
                decimal? kttx = TryParseHalfStepCell(ws.Cell(r, colKttx), r, rawCode, "Điểm KTTX", errors, ref rowFailed);
                decimal? th = hasPractice
                    ? TryParseHalfStepCell(ws.Cell(r, colTh), r, rawCode, "Điểm TH", errors, ref rowFailed)
                    : null;
                decimal? ghp = TryParseHalfStepCell(ws.Cell(r, colGhp), r, rawCode, "Điểm GHP", errors, ref rowFailed);

                if (rowFailed)
                {
                    continue;
                }

                var cleanNote = string.IsNullOrWhiteSpace(rawNote) ? null : rawNote;

                // DEC-ADR-020 #1: When sheet is PartiallyReopenedForCorrection, unchanged locked rows in the workbook are safely skipped,
                // while any attempt to alter a locked student's score/note in Excel is flagged clearly!
                if (sheetStatus == ComponentGradeSheetStatus.PartiallyReopenedForCorrection && !entry.IsUnlockedForCorrection)
                {
                    bool attemptedChange = entry.RegularScore != kttx
                                           || entry.PracticeScore != th
                                           || entry.MidtermScore != ghp
                                           || !string.Equals(entry.EntryNote ?? string.Empty, cleanNote ?? string.Empty, StringComparison.Ordinal);
                    if (attemptedChange)
                    {
                        errors.Add($"Dòng {r} ({rawCode}): Học viên không nằm trong phiếu yêu cầu sửa điểm được Phòng QLĐT mở khóa nên không được thay đổi điểm.");
                    }

                    continue;
                }

                parsedRows.Add(new ParsedExcelGradeRow(
                    GradeEntryId: entry.Id,
                    StudentCode: entry.SnapshotStudentCode,
                    RegularScore: kttx,
                    PracticeScore: th,
                    MidtermScore: ghp,
                    EntryNote: cleanNote));
            }

            if (errors.Count > 0)
            {
                var topErrors = string.Join(" | ", errors.Take(6));
                var suffix = errors.Count > 6 ? $" (và {errors.Count - 6} lỗi khác)" : string.Empty;
                throw new DomainException(
                    "GRADE_EXCEL_VALIDATION_FAILED",
                    $"Tệp Excel có dữ liệu không hợp lệ, hệ thống chưa ghi đè bảng điểm: {topErrors}{suffix}");
            }

            if (parsedRows.Count == 0)
            {
                throw new DomainException(
                    "GRADE_EXCEL_NO_VALID_ROWS",
                    "Không tìm thấy dòng dữ liệu học viên hợp lệ nào cần cập nhật trong tệp Excel.");
            }

            return parsedRows;
        }
    }

    public static byte[] BuildExportExcelWorkbook(
        ComponentGradeDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("BangDiemThanhPhan");

        ws.Cell(1, 1).Value = doc.InstitutionName;
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = $"BẢNG ĐIỂM THÀNH PHẦN HỌC PHẦN: {doc.SubjectCode} – {doc.SubjectName}";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 13;

        ws.Cell(3, 1).Value = $"Mã bảng điểm: {doc.SheetCode} | Lớp học phần: {doc.CourseOfferingCode} | Lớp: {doc.ClassCode} – {doc.ClassName} ({doc.ClassType.ToVietnamese()})";
        ws.Cell(4, 1).Value = $"Năm học – Học kỳ: {doc.AcademicYearName} – {doc.SemesterName} | Khoa: {doc.FacultyName}";
        ws.Cell(5, 1).Value = $"Giảng viên chính: {doc.MainLecturerName} | Trạng thái: {doc.Status.ToVietnamese()} (Lần xác nhận: {doc.ConfirmationVersion})";
        ws.Cell(6, 1).Value = doc.FacultyConfirmedAt.HasValue
            ? $"Khoa xác nhận bởi: {doc.FacultyConfirmedByFullName} lúc {BusinessTime.FormatDateTime(doc.FacultyConfirmedAt.Value)} | Xuất bởi: {exportedBy} lúc {BusinessTime.FormatDateTime(exportedAt)}"
            : $"Bảng điểm chưa có xác nhận chính thức của Khoa | Xuất bởi: {exportedBy} lúc {BusinessTime.FormatDateTime(exportedAt)}";

        var headers = doc.HasPractice
            ? new[] { "STT", "Mã học viên", "Họ và tên", "Lớp", "Điểm KTTX", "Điểm TH", "Điểm GHP", "Điểm BP (làm tròn 0,5)", "Điều kiện BP (>= 5,0)", "Trạng thái xác nhận", "Ghi chú" }
            : new[] { "STT", "Mã học viên", "Họ và tên", "Lớp", "Điểm KTTX", "Điểm GHP", "Điểm BP (làm tròn 0,5)", "Điều kiện BP (>= 5,0)", "Trạng thái xác nhận", "Ghi chú" };

        const int startRow = 8;
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(startRow, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B365D");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int rowIdx = startRow + 1;
        foreach (var r in doc.Rows)
        {
            int col = 1;
            ws.Cell(rowIdx, col++).Value = r.RosterOrderNumber;
            ws.Cell(rowIdx, col++).Value = r.StudentCode;
            ws.Cell(rowIdx, col++).Value = r.StudentFullName;
            ws.Cell(rowIdx, col++).Value = r.SnapshotClassCode;
            ws.Cell(rowIdx, col++).Value = r.RegularScore.HasValue ? r.RegularScore.Value : "—";
            if (doc.HasPractice)
            {
                ws.Cell(rowIdx, col++).Value = r.PracticeScore.HasValue ? r.PracticeScore.Value : "—";
            }

            ws.Cell(rowIdx, col++).Value = r.MidtermScore.HasValue ? r.MidtermScore.Value : "—";
            ws.Cell(rowIdx, col++).Value = r.RoundedBp.HasValue ? r.RoundedBp.Value : "Chưa đủ điểm";
            ws.Cell(rowIdx, col++).Value = r.IsBpEligible switch
            {
                true => "Đạt (>= 5,0)",
                false => "Chưa đạt (< 5,0)",
                _ => "Chưa tính"
            };
            ws.Cell(rowIdx, col++).Value = r.IsFacultyConfirmed
                ? "Khoa đã xác nhận"
                : (r.IsUnlockedForCorrection ? "Đang mở khóa sửa điểm" : "Chưa xác nhận");
            ws.Cell(rowIdx, col).Value = r.EntryNote ?? string.Empty;

            if (r.IsBpEligible == false)
            {
                ws.Row(rowIdx).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF5F5");
            }

            for (int c = 1; c <= headers.Length; c++)
            {
                ws.Cell(rowIdx, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            rowIdx++;
        }

        ws.Columns().AdjustToContents(startRow, Math.Max(startRow, rowIdx - 1), 8, 48);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildExportPdf(
        ComponentGradeDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        var lines = new List<(bool Bold, float Size, string Text)>
        {
            (true, 11f, ToPdfSafeAscii(doc.InstitutionName)),
            (true, 12.5f, ToPdfSafeAscii($"BANG DIEM THANH PHAN HOC PHAN: {doc.SubjectCode} - {doc.SubjectName}")),
            (false, 9.5f, ToPdfSafeAscii($"Ma bang diem: {doc.SheetCode} | Lop hoc phan: {doc.CourseOfferingCode} | Lop: {doc.ClassCode} ({doc.ClassName})")),
            (false, 9.5f, ToPdfSafeAscii($"Hoc ky: {doc.SemesterName} ({doc.AcademicYearName}) | Khoa: {doc.FacultyName} | Giang vien: {doc.MainLecturerName}")),
            (false, 9.5f, ToPdfSafeAscii($"Trang thai: {doc.Status.ToVietnamese()} | Che do TH: {(doc.HasPractice ? "Co Thuc hanh" : "Khong co Thuc hanh")} | Xuat luc: {BusinessTime.FormatDateTime(exportedAt)} boi {exportedBy}")),
            (false, 9f, new string('-', 114)),
            (true, 9f, doc.HasPractice
                ? "STT | Ma HV        | Ho va ten                  | Lop      | KTTX  |  TH   |  GHP  |  BP   | Ket luan BP     | Khoa XN"
                : "STT | Ma HV        | Ho va ten                  | Lop      | KTTX  |  GHP  |  BP   | Ket luan BP     | Khoa XN"),
            (false, 9f, new string('-', 114))
        };

        foreach (var r in doc.Rows)
        {
            var stt = r.RosterOrderNumber.ToString(CultureInfo.InvariantCulture).PadLeft(3);
            var code = Truncate(ToPdfSafeAscii(r.StudentCode), 12).PadRight(12);
            var name = Truncate(ToPdfSafeAscii(r.StudentFullName), 26).PadRight(26);
            var cls = Truncate(ToPdfSafeAscii(r.SnapshotClassCode), 8).PadRight(8);
            var kttx = FormatScoreCol(r.RegularScore);
            var th = FormatScoreCol(r.PracticeScore);
            var ghp = FormatScoreCol(r.MidtermScore);
            var bp = FormatScoreCol(r.RoundedBp);
            var concl = (r.IsBpEligible switch
            {
                true => "Dat (>= 5,0)",
                false => "Khong dat (<5)",
                _ => "Chua du diem"
            }).PadRight(15);
            var xn = r.IsFacultyConfirmed ? "Da XN" : "Chua XN";

            var rowLine = doc.HasPractice
                ? $"{stt} | {code} | {name} | {cls} | {kttx} | {th} | {ghp} | {bp} | {concl} | {xn}"
                : $"{stt} | {code} | {name} | {cls} | {kttx} | {ghp} | {bp} | {concl} | {xn}";

            lines.Add((false, 8.8f, rowLine));
        }

        lines.Add((false, 9f, new string('-', 114)));
        if (doc.FacultyConfirmedAt.HasValue)
        {
            lines.Add((true, 9.5f, ToPdfSafeAscii($"Xac nhan cua Khoa: {doc.FacultyConfirmedByFullName} luc {BusinessTime.FormatDateTime(doc.FacultyConfirmedAt.Value)}")));
        }

        return RenderLandscapePdf14(lines);
    }

    private static string FormatScoreCol(decimal? val)
        => (val.HasValue ? val.Value.ToString("0.0", CultureInfo.GetCultureInfo("vi-VN")) : "  -  ").PadLeft(5);

    private static int DetectHeaderRow(IXLWorksheet ws, int lastRow)
    {
        int maxScan = Math.Min(lastRow, 20);
        for (int r = 1; r <= maxScan; r++)
        {
            int lastCol = Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 0, 20);
            for (int c = 1; c <= lastCol; c++)
            {
                var text = ws.Cell(r, c).GetFormattedString().Trim().ToLowerInvariant();
                if (text.Contains("mã học viên", StringComparison.Ordinal)
                    || text.Contains("ma hoc vien", StringComparison.Ordinal)
                    || text == "mã hv")
                {
                    return r;
                }
            }
        }

        return -1;
    }

    private static int FindColumnByKeywords(IXLWorksheet ws, int headerRow, IReadOnlyList<string> keywords)
    {
        int lastCol = Math.Min(ws.LastColumnUsed()?.ColumnNumber() ?? 0, 20);
        for (int c = 1; c <= lastCol; c++)
        {
            var text = ws.Cell(headerRow, c).GetFormattedString().Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            foreach (var kw in keywords)
            {
                if (text.Contains(kw, StringComparison.Ordinal))
                {
                    return c;
                }
            }
        }

        return -1;
    }

    private static decimal? TryParseHalfStepCell(
        IXLCell cell,
        int rowNumber,
        string studentCode,
        string label,
        List<string> errors,
        ref bool rowFailed)
    {
        if (cell.IsEmpty())
        {
            return null;
        }

        decimal parsed;
        if (cell.DataType == XLDataType.Number)
        {
            parsed = Convert.ToDecimal(cell.GetDouble(), CultureInfo.InvariantCulture);
        }
        else
        {
            var raw = cell.GetFormattedString().Trim();
            if (string.IsNullOrWhiteSpace(raw) || raw is "—" or "-")
            {
                return null;
            }

            var normalized = raw.Replace(',', '.');
            if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out parsed))
            {
                errors.Add($"Dòng {rowNumber} ({studentCode}): {label} '{raw}' không phải là con số hợp lệ.");
                rowFailed = true;
                return null;
            }
        }

        if (parsed < GradeCalculator.MinScore || parsed > GradeCalculator.MaxScore)
        {
            errors.Add($"Dòng {rowNumber} ({studentCode}): {label} '{parsed:0.##}' vượt ngoài thang điểm 0,0 – 10,0.");
            rowFailed = true;
            return null;
        }

        if (!GradeCalculator.IsHalfStepMultiple(parsed))
        {
            errors.Add($"Dòng {rowNumber} ({studentCode}): {label} '{parsed:0.##}' không đúng bậc 0,5 (chỉ nhận 0,0; 0,5; 1,0 ... 10,0).");
            rowFailed = true;
            return null;
        }

        return Math.Round(parsed, 1, MidpointRounding.AwayFromZero);
    }

    private static byte[] RenderLandscapePdf14(IReadOnlyList<(bool Bold, float Size, string Text)> lines)
    {
        const int linesPerPage = 35;
        var pages = lines.Chunk(linesPerPage).ToList();
        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        var objects = new Dictionary<int, string>();
        var pageObjectIds = new List<int>(pages.Count);

        objects[3] = "<< /Type /Font /Subtype /Type1 /BaseFont /Courier /Encoding /WinAnsiEncoding >>";
        objects[4] = "<< /Type /Font /Subtype /Type1 /BaseFont /Courier-Bold /Encoding /WinAnsiEncoding >>";

        for (int p = 0; p < pages.Count; p++)
        {
            int pageObjId = 5 + (p * 2);
            int contentObjId = pageObjId + 1;
            pageObjectIds.Add(pageObjId);

            var sbStream = new StringBuilder();
            sbStream.AppendLine("BT");
            float y = 560f;

            foreach (var (bold, size, text) in pages[p])
            {
                var fontRef = bold ? "/F2" : "/F1";
                var escaped = EscapePdfLiteral(text);
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"{fontRef} {size:0.#} Tf");
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"1 0 0 1 24 {y:0.#} Tm");
                sbStream.AppendLine($"({escaped}) Tj");
                y -= (size + 5.1f);
            }

            sbStream.AppendLine("/F1 8.5 Tf");
            sbStream.AppendLine($"1 0 0 1 735 20 Tm (Trang {p + 1}/{pages.Count}) Tj");
            sbStream.AppendLine("ET");

            var streamContent = sbStream.ToString();
            var streamByteLen = Encoding.ASCII.GetByteCount(streamContent);

            objects[contentObjId] = $"<< /Length {streamByteLen} >>\nstream\n{streamContent}endstream";
            objects[pageObjId] =
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contentObjId} 0 R >>";
        }

        var kidsRefs = string.Join(" ", pageObjectIds.Select(id => $"{id} 0 R"));
        objects[2] = $"<< /Type /Pages /Kids [{kidsRefs}] /Count {pageObjectIds.Count} >>";
        objects[1] = "<< /Type /Catalog /Pages 2 0 R >>";

        int maxObjId = objects.Keys.Max();
        var offsets = new int[maxObjId + 1];

        using var ms = new MemoryStream();
        WriteAscii(ms, "%PDF-1.4\n");

        for (int id = 1; id <= maxObjId; id++)
        {
            offsets[id] = (int)ms.Position;
            WriteAscii(ms, $"{id} 0 obj\n{objects[id]}\nendobj\n");
        }

        int xrefOffset = (int)ms.Position;
        WriteAscii(ms, $"xref\n0 {maxObjId + 1}\n");
        WriteAscii(ms, "0000000000 65535 f \n");
        for (int id = 1; id <= maxObjId; id++)
        {
            WriteAscii(ms, $"{offsets[id]:0000000000} 00000 n \n");
        }

        WriteAscii(ms, $"trailer\n<< /Size {maxObjId + 1} /Root 1 0 R >>\nstartxref\n{xrefOffset}\n%%EOF\n");
        return ms.ToArray();
    }

    private static void WriteAscii(Stream stream, string text)
    {
        var bytes = Encoding.ASCII.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static string EscapePdfLiteral(string input)
        => input
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("(", "\\(", StringComparison.Ordinal)
            .Replace(")", "\\)", StringComparison.Ordinal);

    private static string Truncate(string value, int maxLen)
        => value.Length <= maxLen ? value : $"{value[..(maxLen - 3)]}...";

    private static string ToPdfSafeAscii(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var normalized = raw
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .Replace('–', '-')
            .Replace('—', '-')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(ch is >= ' ' and <= '~' ? ch : ' ');
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }
}
