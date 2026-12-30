using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Examination;

internal sealed record ExamExportDocumentModel(
    string InstitutionName,
    string ExamCode,
    string ExamName,
    ExamType ExamType,
    ExamStatus ExamStatus,
    string AcademicYearName,
    string SemesterName,
    DateOnly StartDate,
    DateOnly EndDate,
    IReadOnlyList<ExamExportRoomSheetModel> Sections);

internal sealed record ExamExportRoomSheetModel(
    string SubjectCode,
    string SubjectName,
    string CourseOfferingCode,
    string FacultyName,
    string ClassCode,
    string ClassName,
    ExamFormat ExamFormat,
    int DurationMinutes,
    DateOnly? SessionDate,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string RoomCodeOrEssayLabel,
    string RoomNameAndLocation,
    int? RoomCapacity,
    string InvigilatorsSummary,
    string? RequiredOralLecturersSummary,
    IReadOnlyList<ExamExportCandidateRowModel> Candidates);

internal sealed record ExamExportCandidateRowModel(
    int OrderIndex,
    string CandidateNumberSbd,
    string StudentCode,
    string StudentFullName,
    string ClassCode,
    decimal ComponentGradeBp,
    ExamCandidateStatus EligibilityStatus,
    string? NoteOrRemovalReason);

/// <summary>
/// In-memory Excel (.xlsx via ClosedXML) and Landscape PDF (%PDF-1.4) generator for Slice 5 Examination Schedules
/// and Room Candidate Rosters (SRS FR-REP-002, DEC-ADR-015, DEC-ADR-023 #1).
/// </summary>
internal static class ExaminationReportExporter
{
    public static byte[] BuildExcelWorkbook(
        ExamExportDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        using var workbook = new XLWorkbook();

        // Sheet 1: Overall Exam Schedule & Room Staffing Summary
        var summaryWs = workbook.Worksheets.Add("LichThi_PhanPhong");
        summaryWs.Cell(1, 1).Value = doc.InstitutionName;
        summaryWs.Cell(1, 1).Style.Font.Bold = true;
        summaryWs.Cell(1, 1).Style.Font.FontSize = 12;

        summaryWs.Cell(2, 1).Value = $"LỊCH THI & PHÂN PHÒNG – {doc.ExamCode} – {doc.ExamName.ToUpperInvariant()}";
        summaryWs.Cell(2, 1).Style.Font.Bold = true;
        summaryWs.Cell(2, 1).Style.Font.FontSize = 13;
        summaryWs.Cell(2, 1).Style.Font.FontColor = XLColor.FromHtml("#0E2446");

        summaryWs.Cell(3, 1).Value =
            $"Loại kỳ thi: {doc.ExamType.ToVietnamese()} | Trạng thái: {doc.ExamStatus.ToVietnamese()} | Học kỳ: {doc.SemesterName} ({doc.AcademicYearName})";
        summaryWs.Cell(4, 1).Value =
            $"Thời gian kỳ thi: {doc.StartDate:dd/MM/yyyy} – {doc.EndDate:dd/MM/yyyy} | Kết xuất lúc: {BusinessTime.FormatDateTime(exportedAt)} | Người xuất: {exportedBy}";

        var sumHeaders = new[]
        {
            "STT", "Mã môn", "Tên môn học", "Lớp học phần", "Lớp", "Hình thức thi",
            "Ngày thi", "Giờ thi", "Phòng thi", "Sĩ số / Sức chứa", "2 Cán bộ coi thi", "Giảng viên vấn đáp"
        };

        for (int c = 0; c < sumHeaders.Length; c++)
        {
            var hCell = summaryWs.Cell(6, c + 1);
            hCell.Value = sumHeaders[c];
            hCell.Style.Font.Bold = true;
            hCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#0E2446");
            hCell.Style.Font.FontColor = XLColor.White;
        }

        int sRow = 7;
        for (int i = 0; i < doc.Sections.Count; i++)
        {
            var sec = doc.Sections[i];
            int activeCount = sec.Candidates.Count(x => x.EligibilityStatus == ExamCandidateStatus.EligibleActive);
            summaryWs.Cell(sRow, 1).Value = i + 1;
            summaryWs.Cell(sRow, 2).Value = sec.SubjectCode;
            summaryWs.Cell(sRow, 3).Value = sec.SubjectName;
            summaryWs.Cell(sRow, 4).Value = sec.CourseOfferingCode;
            summaryWs.Cell(sRow, 5).Value = sec.ClassCode;
            summaryWs.Cell(sRow, 6).Value = sec.ExamFormat.ToVietnamese();
            summaryWs.Cell(sRow, 7).Value = sec.SessionDate.HasValue ? sec.SessionDate.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : "Chưa xếp ngày";
            summaryWs.Cell(sRow, 8).Value = sec.StartTime.HasValue && sec.EndTime.HasValue
                ? $"{sec.StartTime.Value:HH\\:mm} - {sec.EndTime.Value:HH\\:mm}"
                : "—";
            summaryWs.Cell(sRow, 9).Value = sec.RoomCodeOrEssayLabel;
            summaryWs.Cell(sRow, 10).Value = sec.RoomCapacity.HasValue ? $"{activeCount} / {sec.RoomCapacity.Value}" : $"{activeCount} HV";
            summaryWs.Cell(sRow, 11).Value = sec.InvigilatorsSummary;
            summaryWs.Cell(sRow, 12).Value = sec.RequiredOralLecturersSummary ?? "—";
            sRow++;
        }

        summaryWs.Columns().AdjustToContents();

        // Sheet 2: Detailed Candidate & SBD Roster across Selected Rooms/Subjects
        var rosterWs = workbook.Worksheets.Add("DanhSachThiSinh_SBD");
        rosterWs.Cell(1, 1).Value = $"DANH SÁCH THÍ SINH & SỐ BÁO DANH (SBD) – {doc.ExamCode}";
        rosterWs.Cell(1, 1).Style.Font.Bold = true;
        rosterWs.Cell(1, 1).Style.Font.FontSize = 13;

        var rosHeaders = new[]
        {
            "STT", "SBD", "Mã học viên", "Họ và tên thí sinh", "Lớp", "Môn thi",
            "Ngày & Giờ thi", "Phòng thi", "Điểm BP", "Tình trạng dự thi", "Ghi chú"
        };

        for (int c = 0; c < rosHeaders.Length; c++)
        {
            var hCell = rosterWs.Cell(3, c + 1);
            hCell.Value = rosHeaders[c];
            hCell.Style.Font.Bold = true;
            hCell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B3A6B");
            hCell.Style.Font.FontColor = XLColor.White;
        }

        int rRow = 4;
        int globalIdx = 1;
        foreach (var sec in doc.Sections)
        {
            string timeText = sec.SessionDate.HasValue && sec.StartTime.HasValue && sec.EndTime.HasValue
                ? $"{sec.SessionDate.Value:dd/MM/yyyy} ({sec.StartTime.Value:HH\\:mm}-{sec.EndTime.Value:HH\\:mm})"
                : "Chưa xếp ca";

            foreach (var cand in sec.Candidates)
            {
                rosterWs.Cell(rRow, 1).Value = globalIdx++;
                rosterWs.Cell(rRow, 2).Value = cand.CandidateNumberSbd;
                rosterWs.Cell(rRow, 2).Style.Font.Bold = true;
                rosterWs.Cell(rRow, 3).Value = cand.StudentCode;
                rosterWs.Cell(rRow, 4).Value = cand.StudentFullName;
                rosterWs.Cell(rRow, 5).Value = cand.ClassCode;
                rosterWs.Cell(rRow, 6).Value = $"{sec.SubjectCode} – {sec.SubjectName}";
                rosterWs.Cell(rRow, 7).Value = timeText;
                rosterWs.Cell(rRow, 8).Value = sec.RoomCodeOrEssayLabel;
                rosterWs.Cell(rRow, 9).Value = cand.ComponentGradeBp;
                rosterWs.Cell(rRow, 9).Style.NumberFormat.Format = "0.0";
                rosterWs.Cell(rRow, 10).Value = cand.EligibilityStatus.ToVietnamese();
                rosterWs.Cell(rRow, 11).Value = cand.NoteOrRemovalReason ?? string.Empty;
                rRow++;
            }
        }

        rosterWs.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildPdfDocument(
        ExamExportDocumentModel doc,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        var lines = new List<string>
        {
            ToAsciiSafe(doc.InstitutionName),
            ToAsciiSafe($"LICH THI & DANH SACH PHONG THI: {doc.ExamCode} - {doc.ExamName}"),
            ToAsciiSafe($"Loai: {doc.ExamType.ToVietnamese()} | Trang thai: {doc.ExamStatus.ToVietnamese()} | Hoc ky: {doc.SemesterName}"),
            ToAsciiSafe($"Ket xuat luc: {BusinessTime.FormatDateTime(exportedAt)} | Nguoi xuat: {exportedBy}"),
            new('-', 108)
        };

        foreach (var sec in doc.Sections)
        {
            string dateStr = sec.SessionDate.HasValue && sec.StartTime.HasValue && sec.EndTime.HasValue
                ? $"{sec.SessionDate.Value:dd/MM/yyyy} {sec.StartTime.Value:HH\\:mm}-{sec.EndTime.Value:HH\\:mm}"
                : "Chua xep ca";

            lines.Add(ToAsciiSafe(
                $"MON: {sec.SubjectCode} - {sec.SubjectName} | LOP: {sec.ClassCode} | PHONG: {sec.RoomCodeOrEssayLabel} | CA: {dateStr}"));
            lines.Add(ToAsciiSafe(
                $"Hinh thuc: {sec.ExamFormat.ToVietnamese()} | Can bo coi thi: {sec.InvigilatorsSummary}"));

            if (!string.IsNullOrWhiteSpace(sec.RequiredOralLecturersSummary))
            {
                lines.Add(ToAsciiSafe($"Giang vien van dap: {sec.RequiredOralLecturersSummary}"));
            }

            lines.Add("STT  | SBD   | Ma HV        | Ho va ten                     | Lop      | BP   | Trang thai");
            lines.Add(new('-', 108));

            foreach (var c in sec.Candidates)
            {
                var statusShort = c.EligibilityStatus == ExamCandidateStatus.EligibleActive ? "Du DK" : "Da rut (Mat DK)";
                lines.Add(ToAsciiSafe(
                    $"{c.OrderIndex,-4} | {c.CandidateNumberSbd,-5} | {PadOrTrim(c.StudentCode, 12)} | {PadOrTrim(c.StudentFullName, 29)} | {PadOrTrim(c.ClassCode, 8)} | {c.ComponentGradeBp,4:0.0} | {statusShort}"));
            }

            lines.Add(new('-', 108));
        }

        return RenderSimpleLandscapePdf(lines);
    }

    private static string PadOrTrim(string input, int width)
    {
        var clean = ToAsciiSafe(input);
        return clean.Length > width ? clean[..width] : clean.PadRight(width);
    }

    private static string ToAsciiSafe(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var normalized = text
            .Replace('đ', 'd')
            .Replace('Đ', 'D')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (cat == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            sb.Append(ch <= 126 && ch >= 32 ? ch : ' ');
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static byte[] RenderSimpleLandscapePdf(IReadOnlyList<string> allLines)
    {
        const int linesPerPage = 38;
        var pages = new List<List<string>>();
        for (int i = 0; i < allLines.Count; i += linesPerPage)
        {
            pages.Add(allLines.Skip(i).Take(linesPerPage).ToList());
        }

        if (pages.Count == 0)
        {
            pages.Add(["Khong co du lieu"]);
        }

        using var ms = new MemoryStream();
        using var writer = new StreamWriter(ms, Encoding.ASCII, leaveOpen: true);

        var offsets = new List<long>();
        writer.Write("%PDF-1.4\n");
        writer.Flush();

        void StartObj(int id)
        {
            writer.Flush();
            offsets.Add(ms.Position);
            writer.Write($"{id} 0 obj\n");
        }

        // 1: Catalog, 2: Pages, 3: Font (Courier for clean aligned columns)
        StartObj(1);
        writer.Write("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        int firstPageObjId = 4;
        var pageKids = string.Join(" ", Enumerable.Range(0, pages.Count).Select(idx => $"{firstPageObjId + (idx * 2)} 0 R"));

        StartObj(2);
        writer.Write($"<< /Type /Pages /Kids [ {pageKids} ] /Count {pages.Count} >>\nendobj\n");

        StartObj(3);
        writer.Write("<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>\nendobj\n");

        for (int p = 0; p < pages.Count; p++)
        {
            int pageObjId = firstPageObjId + (p * 2);
            int contentObjId = pageObjId + 1;

            var sbStream = new StringBuilder();
            sbStream.Append("BT\n/F1 8.5 Tf\n36 555 Td\n13 TL\n");
            foreach (var line in pages[p])
            {
                var escaped = line.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
                sbStream.Append($"({escaped}) Tj T*\n");
            }
            sbStream.Append("ET\n");
            var streamBytes = Encoding.ASCII.GetBytes(sbStream.ToString());

            StartObj(pageObjId);
            writer.Write($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >> >> /Contents {contentObjId} 0 R >>\nendobj\n");

            StartObj(contentObjId);
            writer.Write($"<< /Length {streamBytes.Length} >>\nstream\n");
            writer.Flush();
            ms.Write(streamBytes, 0, streamBytes.Length);
            writer.Write("\nendstream\nendobj\n");
        }

        writer.Flush();
        long xrefPos = ms.Position;
        int totalObjs = offsets.Count + 1;
        writer.Write($"xref\n0 {totalObjs}\n0000000000 65535 f \n");
        foreach (var off in offsets)
        {
            writer.Write($"{off:D10} 00000 n \n");
        }

        writer.Write($"trailer\n<< /Size {totalObjs} /Root 1 0 R >>\nstartxref\n{xrefPos}\n%%EOF\n");
        writer.Flush();

        return ms.ToArray();
    }
}
