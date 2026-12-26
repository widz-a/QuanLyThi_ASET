using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Generates in-memory Excel (.xlsx via ClosedXML) and basic tabular PDF (%PDF-1.4, zero external PDF dependencies)
/// exports for Electronic Class Journals without writing files to disk (SRS FR-LOG-013, ADR-006, DEC-ADR-015).
/// </summary>
internal static class ClassJournalReportExporter
{
    public static byte[] BuildExcelWorkbook(
        IReadOnlyList<ClassJournalListItemDto> journals,
        IReadOnlyDictionary<Guid, IReadOnlyList<AttendanceRecordItemDto>> absencesByJournal,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        using var workbook = new XLWorkbook();

        // Sheet 1: Danh sách Sổ đầu bài
        var ws = workbook.Worksheets.Add("SoDauBai");

        ws.Cell(1, 1).Value = "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;

        ws.Cell(2, 1).Value = "BÁO CÁO TỔNG HỢP SỔ ĐẦU BÀI ĐIỆN TỬ";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 14;

        ws.Cell(3, 1).Value = $"Thời điểm kết xuất: {BusinessTime.FormatDateTime(exportedAt)} (UTC+7) | Người kết xuất: {exportedBy} | Tổng số buổi: {journals.Count}";
        ws.Cell(3, 1).Style.Font.Italic = true;

        var headers = new[]
        {
            "STT",
            "Ngày dạy",
            "Tiết thực tế",
            "Số tiết",
            "Mã Học phần",
            "Tên Môn học",
            "Lớp (Loại)",
            "Phòng / Địa điểm",
            "Giảng viên trực tiếp",
            "Nội dung bài học thực tế",
            "Hoàn thành ND",
            "Sĩ số",
            "Có mặt",
            "Vắng có phép",
            "Vắng không phép",
            "Trạng thái sổ",
            "Phiên bản",
            "Cảnh báo lệch lịch / vượt tiết"
        };

        const int headerRow = 5;
        for (int c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(headerRow, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B365D");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int row = headerRow + 1;
        int index = 1;
        foreach (var j in journals)
        {
            var warnings = new List<string>();
            if (j.OriginType != ActualLessonOriginType.ScheduledSlot)
            {
                warnings.Add(j.OriginType.ToVietnamese());
            }

            if (j.HasScheduleDiscrepancy && !string.IsNullOrWhiteSpace(j.DiscrepancySummary))
            {
                warnings.Add(j.DiscrepancySummary);
            }

            if (j.ExceedsPeriodThreshold)
            {
                warnings.Add($"Vượt tiết ({j.PeriodVarianceExplanation ?? "Đã giải trình"})");
            }

            ws.Cell(row, 1).Value = index++;
            ws.Cell(row, 2).Value = j.ActualDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            ws.Cell(row, 3).Value = $"Tiết {j.ActualStartPeriod}–{j.ActualEndPeriod}";
            ws.Cell(row, 4).Value = j.ActualPeriodCount;
            ws.Cell(row, 5).Value = j.CourseOfferingCode;
            ws.Cell(row, 6).Value = j.SubjectName;
            ws.Cell(row, 7).Value = $"{j.ClassCode} ({j.ClassType})";
            ws.Cell(row, 8).Value = j.ActualRoomOrLocationName;
            ws.Cell(row, 9).Value = j.IsSubstituteTeaching
                ? $"{j.TaughtByLecturerName} (Dạy thay)"
                : j.TaughtByLecturerName;
            ws.Cell(row, 10).Value = j.LessonContent;
            ws.Cell(row, 11).Value = j.ContentCompletionStatus.ToVietnamese();
            ws.Cell(row, 12).Value = j.RosterCount;
            ws.Cell(row, 13).Value = j.PresentCount;
            ws.Cell(row, 14).Value = j.ExcusedAbsentCount;
            ws.Cell(row, 15).Value = j.UnexcusedAbsentCount;
            ws.Cell(row, 16).Value = j.Status.ToVietnamese();
            ws.Cell(row, 17).Value = $"v{j.CurrentVersionNumber}";
            ws.Cell(row, 18).Value = warnings.Count > 0 ? string.Join(" | ", warnings) : "Bình thường";

            for (int c = 1; c <= headers.Length; c++)
            {
                ws.Cell(row, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            row++;
        }

        ws.Columns().AdjustToContents(5, Math.Max(headerRow, row - 1), 8, 55);

        // Sheet 2: Chi tiết học viên vắng theo buổi
        var wsAbs = workbook.Worksheets.Add("ChiTietHocVienVang");
        wsAbs.Cell(1, 1).Value = "DANH SÁCH HỌC VIÊN VẮNG MẶT GHI NHẬN TRÊN SỔ ĐẦU BÀI";
        wsAbs.Cell(1, 1).Style.Font.Bold = true;
        wsAbs.Cell(1, 1).Style.Font.FontSize = 13;

        var absHeaders = new[]
        {
            "STT",
            "Ngày dạy",
            "Mã Học phần",
            "Lớp",
            "Mã Học viên",
            "Họ và tên Học viên",
            "Phân loại vắng",
            "Số tiết có mặt",
            "Tiết vắng có phép",
            "Tiết vắng không phép",
            "Lý do / Ghi chú",
            "Trạng thái sổ"
        };

        for (int c = 0; c < absHeaders.Length; c++)
        {
            var cell = wsAbs.Cell(3, c + 1);
            cell.Value = absHeaders[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B365D");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int absRow = 4;
        int absIndex = 1;
        foreach (var j in journals)
        {
            if (!absencesByJournal.TryGetValue(j.ElectronicClassJournalId, out var absentItems))
            {
                continue;
            }

            foreach (var a in absentItems)
            {
                wsAbs.Cell(absRow, 1).Value = absIndex++;
                wsAbs.Cell(absRow, 2).Value = j.ActualDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                wsAbs.Cell(absRow, 3).Value = j.CourseOfferingCode;
                wsAbs.Cell(absRow, 4).Value = a.SnapshotClassCode;
                wsAbs.Cell(absRow, 5).Value = a.SnapshotStudentCode;
                wsAbs.Cell(absRow, 6).Value = a.SnapshotStudentFullName;
                wsAbs.Cell(absRow, 7).Value = a.Status.ToVietnamese();
                wsAbs.Cell(absRow, 8).Value = a.AttendedPeriods;
                wsAbs.Cell(absRow, 9).Value = a.ExcusedAbsentPeriods;
                wsAbs.Cell(absRow, 10).Value = a.UnexcusedAbsentPeriods;
                wsAbs.Cell(absRow, 11).Value = a.AbsenceReasonOrNote ?? string.Empty;
                wsAbs.Cell(absRow, 12).Value = j.Status.ToVietnamese();

                for (int c = 1; c <= absHeaders.Length; c++)
                {
                    wsAbs.Cell(absRow, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
                }

                absRow++;
            }
        }

        wsAbs.Columns().AdjustToContents(3, Math.Max(3, absRow - 1), 8, 50);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Builds a valid multi-page %PDF-1.4 document completely in memory with zero external NuGet dependencies.
    /// Uses standard Type1 Helvetica/Helvetica-Bold fonts with safe WinAnsi/ASCII normalization so it renders cleanly in every PDF viewer.
    /// </summary>
    public static byte[] BuildTabularPdf(
        IReadOnlyList<ClassJournalListItemDto> journals,
        IReadOnlyDictionary<Guid, IReadOnlyList<AttendanceRecordItemDto>> absencesByJournal,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        var lines = new List<(bool Bold, float Size, string Text)>
        {
            (true, 13f, "HOC VIEN KY THUAT VA CONG NGHE AN NINH"),
            (true, 15f, "BAO CAO SO DAU BAI DIEN TU (QUANLYTHI_ASET)"),
            (false, 9.5f, $"Thoi diem xuat: {BusinessTime.FormatDateTime(exportedAt)} (UTC+7) | Nguoi xuat: {ToPdfSafeAscii(exportedBy)} | Tong so buoi: {journals.Count}"),
            (false, 9f, new string('-', 128))
        };

        if (journals.Count == 0)
        {
            lines.Add((false, 10f, "Khong co ban ghi So dau bai nao thoa man dieu kien loc trong pham vi du lieu."));
        }
        else
        {
            lines.Add((true, 9.5f, "STT | NGAY DAY   | TIET  | HOC PHAN         | LOP        | GIANG VIEN           | SI SO (CM/CP/KP) | TRANG THAI (VER)"));
            lines.Add((false, 9f, new string('-', 128)));

            int stt = 1;
            foreach (var j in journals)
            {
                var tiet = $"{j.ActualStartPeriod}-{j.ActualEndPeriod} ({j.ActualPeriodCount})";
                var hp = Truncate(ToPdfSafeAscii(j.CourseOfferingCode), 16).PadRight(16);
                var lop = Truncate(ToPdfSafeAscii(j.ClassCode), 10).PadRight(10);
                var gv = Truncate(ToPdfSafeAscii(j.TaughtByLecturerName), 20).PadRight(20);
                var siso = $"{j.RosterCount} ({j.PresentCount}/{j.ExcusedAbsentCount}/{j.UnexcusedAbsentCount})".PadRight(16);
                var st = $"{ToPdfSafeAscii(j.Status.ToVietnamese())} (v{j.CurrentVersionNumber})";

                lines.Add((
                    true,
                    9f,
                    $"{stt,3} | {j.ActualDate:dd/MM/yyyy} | {tiet,-5} | {hp} | {lop} | {gv} | {siso} | {st}"));

                lines.Add((
                    false,
                    8.5f,
                    $"      Phong: {ToPdfSafeAscii(j.ActualRoomOrLocationName)} | Noi dung: {Truncate(ToPdfSafeAscii(j.LessonContent), 88)}"));

                if (j.HasScheduleDiscrepancy && !string.IsNullOrWhiteSpace(j.DiscrepancySummary))
                {
                    lines.Add((false, 8.5f, $"      [Canh bao lech lich]: {Truncate(ToPdfSafeAscii(j.DiscrepancySummary), 102)}"));
                }

                if (j.ExceedsPeriodThreshold)
                {
                    lines.Add((false, 8.5f, $"      [Giai trinh vuot tiet]: {Truncate(ToPdfSafeAscii(j.PeriodVarianceExplanation ?? string.Empty), 100)}"));
                }

                if (absencesByJournal.TryGetValue(j.ElectronicClassJournalId, out var absentList) && absentList.Count > 0)
                {
                    var absentSummary = string.Join(
                        ", ",
                        absentList.Select(a =>
                            $"{ToPdfSafeAscii(a.SnapshotStudentCode)} {ToPdfSafeAscii(a.SnapshotStudentFullName)} ({(a.Status == LessonAttendanceStatus.ExcusedAbsence ? $"CP:{a.ExcusedAbsentPeriods}t" : $"KP:{a.UnexcusedAbsentPeriods}t")})"));
                    lines.Add((false, 8.5f, $"      HV vang: {Truncate(absentSummary, 110)}"));
                }

                lines.Add((false, 8f, new string('.', 128)));
                stt++;
            }
        }

        return RenderLandscapePdf14(lines);
    }

    private static byte[] RenderLandscapePdf14(IReadOnlyList<(bool Bold, float Size, string Text)> lines)
    {
        // A4 Landscape: 842 x 595 pt
        const int linesPerPage = 34;
        var pages = lines
            .Chunk(linesPerPage)
            .ToList();

        if (pages.Count == 0)
        {
            pages.Add([]);
        }

        // Object numbering:
        // 1: Catalog
        // 2: Pages root
        // 3: Font F1 (Courier / Helvetica regular - Courier keeps tabular columns strictly aligned!)
        // 4: Font F2 (Courier-Bold)
        // For each page i (0..N-1): PageObj = 5 + 2*i, ContentObj = 6 + 2*i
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
            float y = 555f;

            foreach (var (bold, size, text) in pages[p])
            {
                var fontRef = bold ? "/F2" : "/F1";
                var escaped = EscapePdfLiteral(text);
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"{fontRef} {size:0.#} Tf");
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"1 0 0 1 32 {y:0.#} Tm");
                sbStream.AppendLine($"({escaped}) Tj");
                y -= (size + 5.5f);
            }

            // Footer page number
            sbStream.AppendLine("/F1 8.5 Tf");
            sbStream.AppendLine($"1 0 0 1 730 22 Tm (Trang {p + 1}/{pages.Count}) Tj");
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
