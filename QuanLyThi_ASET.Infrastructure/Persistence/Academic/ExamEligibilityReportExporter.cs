using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

internal sealed record EligibilityReportDocumentModel(
    string DocumentCode,
    int VersionNumber,
    EligibilityApprovalStatus Status,
    bool IsFromFrozenSnapshot,
    string? IntegrityHashSha256,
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
    decimal MaxAllowedAbsenceRatePercent,
    bool IncludeExcusedAbsencesInRate,
    decimal MinRequiredBp,
    int TotalStudentsCount,
    int EligibleCount,
    int IneligibleCount,
    int NeedsDataCount,
    string PreparedByFullName,
    DateTimeOffset PreparedAt,
    string? ApprovedByFullName,
    DateTimeOffset? ApprovedAt,
    string? ApprovalNotes,
    IReadOnlyList<EligibilityReportStudentRowModel> Rows);

internal sealed record EligibilityReportStudentRowModel(
    int RosterOrderNumber,
    string StudentCode,
    string StudentFullName,
    string SnapshotClassCode,
    StudentStatus StudentStatus,
    int TotalPlannedPeriods,
    int AttendedPeriods,
    int ExcusedAbsentPeriods,
    int UnexcusedAbsentPeriods,
    int TotalAbsentPeriods,
    int EvaluatedAbsentPeriods,
    decimal? AttendanceRatePercentage,
    decimal? ComponentGradeBp,
    bool IsComponentGradeConfirmed,
    EligibilityClassification Classification,
    string ReasonSummary,
    string? ReviewerComparisonNote,
    DateTimeOffset AssessedAt);

/// <summary>
/// Generates in-memory Excel (.xlsx via ClosedXML) and multi-page landscape PDF (%PDF-1.4, zero extra NuGet packages)
/// documents for Slice 3D Exam Eligibility Approval Records &amp; Frozen Snapshots (SRS FR-ELG-005, FR-ELG-007, FR-ELG-008, ADR-015).
/// </summary>
internal static class ExamEligibilityReportExporter
{
    public static byte[] BuildExcelWorkbook(
        EligibilityReportDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        using var workbook = new XLWorkbook();

        // Sheet 1: Toàn văn Biên bản xét duyệt tư cách dự thi
        var wsMain = workbook.Worksheets.Add("1_TongHopBienBan");
        WriteDocumentBanner(wsMain, doc, exportedAt, exportedBy, "BIÊN BẢN XÉT DUYỆT TƯ CÁCH DỰ THI KẾT THÚC HỌC PHẦN");
        WriteStudentTable(wsMain, startRow: 10, doc.Rows);

        // Sheet 2: Danh sách Học viên Đủ điều kiện dự thi (đầu vào chính thức cho Kỳ thi - FR-ELG-010)
        var wsEligible = workbook.Worksheets.Add("2_DuDieuKienDuThi");
        WriteDocumentBanner(wsEligible, doc, exportedAt, exportedBy, "DANH SÁCH HỌC VIÊN ĐỦ ĐIỀU KIỆN DỰ THI");
        WriteStudentTable(
            wsEligible,
            startRow: 10,
            doc.Rows.Where(r => r.Classification == EligibilityClassification.Eligible).ToList());

        // Sheet 3: Danh sách Chưa đủ điều kiện & Chờ bổ sung dữ liệu kèm lý do
        var wsExceptions = workbook.Worksheets.Add("3_ChuaDuDK_ChoBoSung");
        WriteDocumentBanner(wsExceptions, doc, exportedAt, exportedBy, "DANH SÁCH HỌC VIÊN CHƯA ĐỦ ĐIỀU KIỆN / CHỜ BỔ SUNG DỮ LIỆU");
        WriteStudentTable(
            wsExceptions,
            startRow: 10,
            doc.Rows.Where(r => r.Classification != EligibilityClassification.Eligible).ToList());

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildTabularPdf(
        EligibilityReportDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        var sourceLabel = doc.IsFromFrozenSnapshot
            ? $"BAN CHOT BAT BIEN (SHA-256: {doc.IntegrityHashSha256?[..Math.Min(16, doc.IntegrityHashSha256.Length)]}...)"
            : $"BAN HIEN HANH ({ToPdfSafeAscii(doc.Status.ToVietnamese())})";

        var lines = new List<(bool Bold, float Size, string Text)>
        {
            (true, 12.5f, ToPdfSafeAscii(doc.InstitutionName.ToUpperInvariant())),
            (true, 14f, $"BIEN BAN XET DUYET TU CACH DU THI KET THUC HOC PHAN - {ToPdfSafeAscii(doc.DocumentCode)} (V{doc.VersionNumber})"),
            (false, 8.8f, $"Khoa: {ToPdfSafeAscii(doc.FacultyName)} | Nam hoc: {ToPdfSafeAscii(doc.AcademicYearName)} | Hoc ky: {ToPdfSafeAscii(doc.SemesterName)}"),
            (false, 8.8f, $"Hoc phan: {ToPdfSafeAscii(doc.CourseOfferingCode)} - {ToPdfSafeAscii(doc.SubjectName)} | Lop: {ToPdfSafeAscii(doc.ClassCode)} ({ToPdfSafeAscii(doc.ClassType.ToShortVietnamese())})"),
            (false, 8.8f, $"Quy tac ap dung: Ty le vang <= {doc.MaxAllowedAbsenceRatePercent:0.##}% tiet KH ({(doc.IncludeExcusedAbsencesInRate ? "CP+KP" : "Chi KP")}) | Diem BP >= {doc.MinRequiredBp:0.#} (Khoa XN) | Trang thai: Dang hoc"),
            (true, 9f, $"Tong so: {doc.TotalStudentsCount} HV | Du dieu kien: {doc.EligibleCount} | Chua du dieu kien: {doc.IneligibleCount} | Cho bo sung du lieu: {doc.NeedsDataCount} | Nguon: {sourceLabel}"),
            (false, 8.5f, $"Nguoi lap: {ToPdfSafeAscii(doc.PreparedByFullName)} ({BusinessTime.FormatDateTime(doc.PreparedAt)}) | Chu nhiem phe duyet: {ToPdfSafeAscii(doc.ApprovedByFullName ?? "Chua phe duyet")} {(doc.ApprovedAt.HasValue ? $"({BusinessTime.FormatDateTime(doc.ApprovedAt.Value)})" : "")}"),
            (false, 8.5f, new string('-', 132)),
            (true, 8.4f, "STT | MA HV      | HO VA TEN          | LOP      | TT HV    | VANG/KH (%)  | DIEM BP | KET LUAN TU CACH | LY DO / GHI CHU"),
            (false, 8.4f, new string('-', 132))
        };

        if (doc.Rows.Count == 0)
        {
            lines.Add((false, 9.5f, "Khong co du lieu hoc vien trong danh sach xet duyet."));
        }
        else
        {
            foreach (var r in doc.Rows)
            {
                var code = Truncate(ToPdfSafeAscii(r.StudentCode), 10).PadRight(10);
                var name = Truncate(ToPdfSafeAscii(r.StudentFullName), 18).PadRight(18);
                var cls = Truncate(ToPdfSafeAscii(r.SnapshotClassCode), 8).PadRight(8);
                var stStatus = Truncate(ToPdfSafeAscii(r.StudentStatus.ToVietnamese()), 8).PadRight(8);
                var attStr = r.TotalPlannedPeriods > 0 && r.AttendanceRatePercentage.HasValue
                    ? $"{r.EvaluatedAbsentPeriods}/{r.TotalPlannedPeriods} ({r.AttendanceRatePercentage.Value:0.##}%)"
                    : $"{r.EvaluatedAbsentPeriods}/0 (N/A)";
                var bpStr = r.ComponentGradeBp.HasValue
                    ? (r.IsComponentGradeConfirmed ? $"{r.ComponentGradeBp.Value:0.0} (XN)" : $"{r.ComponentGradeBp.Value:0.0}(Chua)")
                    : "Chua co";
                var clsResult = r.Classification switch
                {
                    EligibilityClassification.Eligible => "DU DIEU KIEN",
                    EligibilityClassification.Ineligible => "CHUA DU DK",
                    _ => "CHO BO SUNG"
                };
                var reasonText = !string.IsNullOrWhiteSpace(r.ReviewerComparisonNote)
                    ? $"{r.ReasonSummary} [Ghi chu: {r.ReviewerComparisonNote}]"
                    : r.ReasonSummary;
                var reasonAscii = Truncate(ToPdfSafeAscii(reasonText), 31);

                lines.Add((
                    r.Classification == EligibilityClassification.Ineligible,
                    8.2f,
                    $"{r.RosterOrderNumber,3} | {code} | {name} | {cls} | {stStatus} | {attStr,-12} | {bpStr,-7} | {clsResult,-16} | {reasonAscii}"));
            }
        }

        lines.Add((false, 8.5f, new string('-', 132)));
        lines.Add((
            false,
            8.5f,
            $"Xuat bao cao luc: {BusinessTime.FormatDateTime(exportedAt)} (UTC+7) boi {ToPdfSafeAscii(exportedBy)} | Nguoi lap: {ToPdfSafeAscii(doc.PreparedByFullName)} | Chu nhiem lop phe duyet: {ToPdfSafeAscii(doc.ApprovedByFullName ?? "____________________")}"));

        return RenderLandscapePdf14(lines);
    }

    private static void WriteDocumentBanner(
        IXLWorksheet ws,
        EligibilityReportDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy,
        string sectionTitle)
    {
        ws.Cell(1, 1).Value = doc.InstitutionName.ToUpperInvariant();
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;

        ws.Cell(2, 1).Value = $"{sectionTitle} – MÃ BIÊN BẢN: {doc.DocumentCode} (PHIÊN BẢN V{doc.VersionNumber})";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 14;

        ws.Cell(3, 1).Value =
            $"Năm học: {doc.AcademicYearName} | Học kỳ: {doc.SemesterName} | Khoa: {doc.FacultyName}";
        ws.Cell(4, 1).Value =
            $"Học phần: {doc.CourseOfferingCode} – {doc.SubjectName} ({doc.SubjectCode}) | Lớp: {doc.ClassCode} – {doc.ClassName} ({doc.ClassType.ToVietnamese()})";
        ws.Cell(5, 1).Value =
            $"Trạng thái biên bản: {doc.Status.ToVietnamese()} | Nguồn dữ liệu: {(doc.IsFromFrozenSnapshot ? $"Bản chốt bất biến (SHA-256: {doc.IntegrityHashSha256})" : "Bản làm việc hiện hành")}";
        ws.Cell(6, 1).Value =
            $"Tiêu chuẩn xét: Đang học | Tỷ lệ vắng <= {doc.MaxAllowedAbsenceRatePercent:0.##}% tổng tiết kế hoạch ({(doc.IncludeExcusedAbsencesInRate ? "Tính vắng có phép + không phép" : "Chỉ tính vắng không phép")}) | Điểm bộ phận BP >= {doc.MinRequiredBp:0.#} (Khoa đã xác nhận)";
        ws.Cell(7, 1).Value =
            $"Tổng quân số xét: {doc.TotalStudentsCount} | Đủ điều kiện: {doc.EligibleCount} | Chưa đủ điều kiện: {doc.IneligibleCount} | Chờ bổ sung dữ liệu: {doc.NeedsDataCount}";
        ws.Cell(7, 1).Style.Font.Bold = true;

        ws.Cell(8, 1).Value =
            $"Người lập: {doc.PreparedByFullName} ({BusinessTime.FormatDateTime(doc.PreparedAt)}) | Chủ nhiệm lớp phê duyệt cuối cùng: {doc.ApprovedByFullName ?? "Chưa phê duyệt"} {(doc.ApprovedAt.HasValue ? $"({BusinessTime.FormatDateTime(doc.ApprovedAt.Value)})" : "")} | Kết xuất lúc: {BusinessTime.FormatDateTime(exportedAt)} bởi {exportedBy}";
        ws.Cell(8, 1).Style.Font.Italic = true;
    }

    private static void WriteStudentTable(
        IXLWorksheet ws,
        int startRow,
        IReadOnlyList<EligibilityReportStudentRowModel> rows)
    {
        var headers = new[]
        {
            "STT",
            "Mã Học viên",
            "Họ và tên Học viên",
            "Lớp khi mở HP",
            "Trạng thái học tập",
            "Tổng tiết KH",
            "Tiết có mặt",
            "Tiết vắng CP",
            "Tiết vắng KP",
            "Tổng tiết vắng",
            "Tỷ lệ vắng (%)",
            "Điểm BP",
            "Khoa XN BP",
            "Kết luận Tư cách dự thi",
            "Lý do / Diễn giải chi tiết",
            "Ghi chú đối chiếu",
            "Thời điểm đánh giá"
        };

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
        foreach (var r in rows)
        {
            ws.Cell(rowIdx, 1).Value = r.RosterOrderNumber;
            ws.Cell(rowIdx, 2).Value = r.StudentCode;
            ws.Cell(rowIdx, 3).Value = r.StudentFullName;
            ws.Cell(rowIdx, 4).Value = r.SnapshotClassCode;
            ws.Cell(rowIdx, 5).Value = r.StudentStatus.ToVietnamese();
            ws.Cell(rowIdx, 6).Value = r.TotalPlannedPeriods;
            ws.Cell(rowIdx, 7).Value = r.AttendedPeriods;
            ws.Cell(rowIdx, 8).Value = r.ExcusedAbsentPeriods;
            ws.Cell(rowIdx, 9).Value = r.UnexcusedAbsentPeriods;
            ws.Cell(rowIdx, 10).Value = r.TotalAbsentPeriods;
            ws.Cell(rowIdx, 11).Value = r.AttendanceRatePercentage.HasValue
                ? $"{r.AttendanceRatePercentage.Value:0.##}%"
                : "Chưa có KH";
            ws.Cell(rowIdx, 12).Value = r.ComponentGradeBp.HasValue
                ? r.ComponentGradeBp.Value
                : "Chưa có";
            ws.Cell(rowIdx, 13).Value = r.IsComponentGradeConfirmed ? "Đã xác nhận" : "Chưa xác nhận";
            ws.Cell(rowIdx, 14).Value = r.Classification.ToVietnamese();
            ws.Cell(rowIdx, 15).Value = r.ReasonSummary;
            ws.Cell(rowIdx, 16).Value = r.ReviewerComparisonNote ?? string.Empty;
            ws.Cell(rowIdx, 17).Value = BusinessTime.FormatDateTime(r.AssessedAt);

            if (r.Classification == EligibilityClassification.Ineligible)
            {
                ws.Row(rowIdx).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF5F5");
            }
            else if (r.Classification == EligibilityClassification.NeedsData)
            {
                ws.Row(rowIdx).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF9DB");
            }

            for (int c = 1; c <= headers.Length; c++)
            {
                ws.Cell(rowIdx, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            rowIdx++;
        }

        ws.Columns().AdjustToContents(startRow, Math.Max(startRow, rowIdx - 1), 8, 56);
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
