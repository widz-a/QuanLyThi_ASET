using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Academic;

/// <summary>
/// Generates in-memory Excel (.xlsx via ClosedXML) and multi-page landscape tabular PDF (%PDF-1.4, zero external PDF packages)
/// reports for Slice 3C Student Course Attendance Summaries &amp; Statistics (SRS FR-ATT-004, FR-ATT-007, ADR-006).
/// </summary>
internal static class AttendanceReportExporter
{
    public static byte[] BuildExcelWorkbook(
        IReadOnlyList<StudentCourseAttendanceItemDto> items,
        IReadOnlyList<AttendanceStatisticsRowDto> statisticsByClass,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        using var workbook = new XLWorkbook();

        // Sheet 1: Hồ sơ chuyên cần chi tiết theo Học viên - Học phần
        var ws = workbook.Worksheets.Add("TongHopChuyenCan");

        ws.Cell(1, 1).Value = "HỌC VIỆN KỸ THUẬT VÀ CÔNG NGHỆ AN NINH";
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 12;

        ws.Cell(2, 1).Value = "BÁO CÁO TỔNG HỢP CHUYÊN CẦN HỌC VIÊN THEO HỌC PHẦN (QUY TẮC TỶ LỆ 20% TIẾT KẾ HOẠCH)";
        ws.Cell(2, 1).Style.Font.Bold = true;
        ws.Cell(2, 1).Style.Font.FontSize = 14;

        ws.Cell(3, 1).Value =
            $"Thời điểm kết xuất: {BusinessTime.FormatDateTime(exportedAt)} (UTC+7) | Người kết xuất: {exportedBy} | Tổng số hồ sơ: {items.Count}";
        ws.Cell(3, 1).Style.Font.Italic = true;

        var headers = new[]
        {
            "STT",
            "Học kỳ",
            "Mã Học phần",
            "Tên Môn học",
            "Khoa",
            "Lớp (Loại)",
            "Mã Học viên",
            "Họ và tên Học viên",
            "Tổng tiết KH",
            "Buổi Đã XN (Nháp)",
            "Tiết tham gia",
            "Tiết vắng CP",
            "Tiết vắng KP",
            "Tổng tiết vắng",
            "Tỷ lệ vắng (%)",
            "Ngưỡng tối đa (%)",
            "Tiết phép còn lại",
            "Kết quả ĐK Chuyên cần",
            "Mức cảnh báo",
            "Diễn giải chi tiết"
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
        int stt = 1;
        foreach (var item in items)
        {
            ws.Cell(row, 1).Value = stt++;
            ws.Cell(row, 2).Value = item.SemesterCode;
            ws.Cell(row, 3).Value = item.CourseOfferingCode;
            ws.Cell(row, 4).Value = item.SubjectName;
            ws.Cell(row, 5).Value = item.FacultyName;
            ws.Cell(row, 6).Value = $"{item.ClassCode} ({item.ClassType})";
            ws.Cell(row, 7).Value = item.StudentCode;
            ws.Cell(row, 8).Value = item.StudentFullName;
            ws.Cell(row, 9).Value = item.TotalPlannedPeriods;
            ws.Cell(row, 10).Value = item.UnconfirmedSessionsCount > 0
                ? $"{item.ConfirmedSessionsCount} (+{item.UnconfirmedSessionsCount} nháp)"
                : item.ConfirmedSessionsCount.ToString(CultureInfo.InvariantCulture);
            ws.Cell(row, 11).Value = item.TotalAttendedPeriods;
            ws.Cell(row, 12).Value = item.ExcusedAbsentPeriods;
            ws.Cell(row, 13).Value = item.UnexcusedAbsentPeriods;
            ws.Cell(row, 14).Value = item.TotalAbsentPeriods;
            ws.Cell(row, 15).Value = item.AttendanceRatePercentage.HasValue
                ? $"{item.AttendanceRatePercentage.Value:0.##}%"
                : "Chưa có KH";
            ws.Cell(row, 16).Value = $"{item.MaxAllowedAbsenceRatePercentage:0.##}%";
            ws.Cell(row, 17).Value = item.RemainingAllowedAbsentPeriods?.ToString(CultureInfo.InvariantCulture) ?? "—";
            ws.Cell(row, 18).Value = item.EligibilityResult.ToVietnamese();
            ws.Cell(row, 19).Value = item.WarningLevel.ToVietnamese();
            ws.Cell(row, 20).Value = item.ReasonSummary;

            if (item.EligibilityResult == AttendanceEligibilityOutcome.Ineligible)
            {
                ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF5F5");
            }
            else if (item.WarningLevel == AttendanceWarningLevel.ApproachingThreshold)
            {
                ws.Row(row).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF9DB");
            }

            for (int c = 1; c <= headers.Length; c++)
            {
                ws.Cell(row, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            row++;
        }

        ws.Columns().AdjustToContents(5, Math.Max(headerRow, row - 1), 8, 55);

        // Sheet 2: Thống kê chuyên cần theo Lớp / Trung đội
        var wsStats = workbook.Worksheets.Add("ThongKeTheoLop");
        wsStats.Cell(1, 1).Value = "THỐNG KÊ CHUYÊN CẦN THEO LỚP / TRUNG ĐỘI (FR-ATT-004)";
        wsStats.Cell(1, 1).Style.Font.Bold = true;
        wsStats.Cell(1, 1).Style.Font.FontSize = 13;

        var statHeaders = new[]
        {
            "STT",
            "Mã Lớp / Đơn vị",
            "Tên Lớp / Đơn vị",
            "Loại Lớp",
            "Số Học phần",
            "Tổng lượt HV-HP",
            "Đạt ĐK (<= 20%)",
            "Vượt ngưỡng (> 20%)",
            "Cận ngưỡng (15%-20%)",
            "Thiếu tiết KH",
            "Tổng tiết tham gia",
            "Tổng tiết vắng CP",
            "Tổng tiết vắng KP",
            "Tỷ lệ vắng chung (%)"
        };

        for (int c = 0; c < statHeaders.Length; c++)
        {
            var cell = wsStats.Cell(3, c + 1);
            cell.Value = statHeaders[c];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1B365D");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        }

        int sRow = 4;
        int sIdx = 1;
        foreach (var st in statisticsByClass)
        {
            wsStats.Cell(sRow, 1).Value = sIdx++;
            wsStats.Cell(sRow, 2).Value = st.GroupCode;
            wsStats.Cell(sRow, 3).Value = st.GroupName;
            wsStats.Cell(sRow, 4).Value = st.ClassType?.ToString() ?? "—";
            wsStats.Cell(sRow, 5).Value = st.DistinctCourseOfferingsCount;
            wsStats.Cell(sRow, 6).Value = st.TotalStudentCourseRecords;
            wsStats.Cell(sRow, 7).Value = st.EligibleRecordsCount;
            wsStats.Cell(sRow, 8).Value = st.ExceededIneligibleCount;
            wsStats.Cell(sRow, 9).Value = st.ApproachingThresholdCount;
            wsStats.Cell(sRow, 10).Value = st.MissingPlannedPeriodsCount;
            wsStats.Cell(sRow, 11).Value = st.TotalConfirmedAttendedPeriods;
            wsStats.Cell(sRow, 12).Value = st.TotalExcusedAbsentPeriods;
            wsStats.Cell(sRow, 13).Value = st.TotalUnexcusedAbsentPeriods;
            wsStats.Cell(sRow, 14).Value = st.OverallAbsenceRatePercentage.HasValue
                ? $"{st.OverallAbsenceRatePercentage.Value:0.##}%"
                : "—";

            for (int c = 1; c <= statHeaders.Length; c++)
            {
                wsStats.Cell(sRow, c).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
            }

            sRow++;
        }

        wsStats.Columns().AdjustToContents(3, Math.Max(3, sRow - 1), 8, 45);

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    public static byte[] BuildTabularPdf(
        IReadOnlyList<StudentCourseAttendanceItemDto> items,
        DateTimeOffset exportedAt,
        string exportedBy)
    {
        int eligible = items.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.Eligible);
        int ineligible = items.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.Ineligible);
        int missing = items.Count(x => x.EligibilityResult == AttendanceEligibilityOutcome.UndeterminedMissingPlannedPeriods);

        var lines = new List<(bool Bold, float Size, string Text)>
        {
            (true, 13f, "HOC VIEN KY THUAT VA CONG NGHE AN NINH"),
            (true, 14.5f, "BAO CAO TONG HOP CHUYEN CAN HOC VIEN THEO HOC PHAN (QUY TAC 20%)"),
            (false, 9f, $"Thoi diem xuat: {BusinessTime.FormatDateTime(exportedAt)} (UTC+7) | Nguoi xuat: {ToPdfSafeAscii(exportedBy)}"),
            (false, 9f, $"Tong ho so: {items.Count} | Dat (<=20%): {eligible} | Khong du DK (>20%): {ineligible} | Cho tiet KH: {missing}"),
            (false, 9f, new string('-', 128))
        };

        if (items.Count == 0)
        {
            lines.Add((false, 10f, "Khong co ho so chuyen can nao thoa man dieu kien loc trong pham vi phan quyen."));
        }
        else
        {
            lines.Add((true, 8.8f, "STT | MA HV      | HO VA TEN            | LOP        | HOC PHAN         | KH  | CM  | CP/KP | VANG/KH (%)  | KET QUA"));
            lines.Add((false, 8.5f, new string('-', 128)));

            int stt = 1;
            foreach (var it in items)
            {
                var code = Truncate(ToPdfSafeAscii(it.StudentCode), 10).PadRight(10);
                var name = Truncate(ToPdfSafeAscii(it.StudentFullName), 20).PadRight(20);
                var cls = Truncate(ToPdfSafeAscii(it.ClassCode), 10).PadRight(10);
                var hp = Truncate(ToPdfSafeAscii(it.CourseOfferingCode), 16).PadRight(16);
                var cpkp = $"{it.ExcusedAbsentPeriods}/{it.UnexcusedAbsentPeriods}".PadRight(5);
                var rateStr = it.AttendanceRatePercentage.HasValue
                    ? $"{it.EvaluatedAbsentPeriods}/{it.TotalPlannedPeriods} ({it.AttendanceRatePercentage.Value:0.##}%)"
                    : $"{it.EvaluatedAbsentPeriods}/0 (N/A)";
                var res = it.EligibilityResult switch
                {
                    AttendanceEligibilityOutcome.Eligible => "DAT (<=20%)",
                    AttendanceEligibilityOutcome.Ineligible => "CAM THI (>20%)",
                    _ => "CHO TIET KH"
                };

                lines.Add((
                    it.ExceedsAbsenceLimit,
                    8.5f,
                    $"{stt,3} | {code} | {name} | {cls} | {hp} | {it.TotalPlannedPeriods,3} | {it.TotalAttendedPeriods,3} | {cpkp} | {rateStr,-12} | {res}"));

                stt++;
            }
        }

        return RenderLandscapePdf14(lines);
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
            float y = 555f;

            foreach (var (bold, size, text) in pages[p])
            {
                var fontRef = bold ? "/F2" : "/F1";
                var escaped = EscapePdfLiteral(text);
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"{fontRef} {size:0.#} Tf");
                sbStream.AppendLine(CultureInfo.InvariantCulture, $"1 0 0 1 28 {y:0.#} Tm");
                sbStream.AppendLine($"({escaped}) Tj");
                y -= (size + 5.2f);
            }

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
