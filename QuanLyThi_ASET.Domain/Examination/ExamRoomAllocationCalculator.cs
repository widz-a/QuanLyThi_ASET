using System.Globalization;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;

namespace QuanLyThi_ASET.Domain.Examination;

public sealed record ExamCandidateSeedInput(
    Guid StudentId,
    Guid ClassId,
    string ClassCode,
    string StudentCode,
    string StudentFullName,
    int RosterOrderNumber,
    decimal ComponentGradeBp,
    Guid? SourceApprovalSnapshotId);

public sealed record OrderedCandidateSbdAssignment(
    Guid StudentId,
    Guid ClassId,
    string ClassCode,
    string StudentCode,
    string StudentFullName,
    int RosterOrderNumber,
    int CandidateOrderNumber,
    string CandidateNumberSbd,
    decimal ComponentGradeBp,
    Guid? SourceApprovalSnapshotId);

public sealed record PhysicalExamRoomSpec(
    Guid ExamRoomId,
    string RoomCode,
    string RoomName,
    int Capacity,
    bool IsActive);

public sealed record RoomCandidateSliceResult(
    int RoomOrderNumber,
    Guid ExamRoomId,
    string RoomCode,
    string RoomName,
    int RoomCapacity,
    Guid ClassId,
    IReadOnlyList<Guid> AssignedStudentIds);

/// <summary>
/// Pure domain service enforcing Slice 5 SBD generation &amp; sequential non-random room allocation invariants:
/// - No mixing of students from different classes in a single room across ALL exam types (SRS FR-EX-008, Section 4 #1, DEC-ADR-020 #2).
/// - Never exceed room capacity (SRS FR-EX-008, Section 4 #2).
/// - Sequential allocation in list order, never random (SRS FR-EX-009).
/// - EndOfCourse SBD follows class roster order; Retake/Improvement/Supplementary SBD sorts by Vietnamese name with StudentCode tie-breaker (FR-EX-010..011).
/// - SBD display format is 3-digit zero-padded ("001", "002", ...) within each class/subject exam (DEC-ADR-023 #1 - Option 1B), unchanged across room splits.
/// </summary>
public static class ExamRoomAllocationCalculator
{
    private static readonly CompareInfo VietnameseComparer = CultureInfo.GetCultureInfo("vi-VN").CompareInfo;

    /// <summary>
    /// Formats a 1-based candidate sequence number into a 3-digit zero-padded SBD ("001", "002", ...; "1000" for >= 1000) (DEC-ADR-023 #1).
    /// </summary>
    public static string FormatCandidateNumberSbd(int candidateOrderNumber)
    {
        Guard.Ensure(
            candidateOrderNumber >= 1,
            "SBD_ORDER_INVALID",
            "Số thứ tự cấp Số báo danh (SBD) phải lớn hơn hoặc bằng 1.");

        return candidateOrderNumber.ToString("D3", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Orders eligible candidates of a single class deterministically according to <paramref name="examType"/>
    /// and assigns stable 3-digit SBD numbers ("001", "002", ...) (FR-EX-010, FR-EX-011, DEC-ADR-020 #2, DEC-ADR-023 #1).
    /// </summary>
    public static IReadOnlyList<OrderedCandidateSbdAssignment> OrderAndAssignSbd(
        ExamType examType,
        Guid expectedClassId,
        IReadOnlyCollection<ExamCandidateSeedInput> candidates,
        int startingOrderNumber = 1)
    {
        Guard.Ensure(
            expectedClassId != Guid.Empty,
            "EXAM_CLASS_REQUIRED",
            "Bắt buộc xác định Lớp của môn thi trước khi cấp Số báo danh.");

        Guard.Ensure(
            startingOrderNumber >= 1,
            "SBD_START_ORDER_INVALID",
            "Số thứ tự bắt đầu cấp SBD không hợp lệ.");

        if (candidates is null || candidates.Count == 0)
        {
            return [];
        }

        var seenStudents = new HashSet<Guid>();
        foreach (var c in candidates)
        {
            Guard.Ensure(
                c.ClassId == expectedClassId,
                "EXAM_MIXED_CLASSES_FORBIDDEN",
                "Quy tắc cứng: Không được phép trộn học viên của hai lớp khác nhau trong cùng một danh sách phòng/môn thi (FR-EX-008, DEC-ADR-020 #2).");

            Guard.Ensure(
                seenStudents.Add(c.StudentId),
                "EXAM_DUPLICATE_CANDIDATE",
                $"Học viên '{c.StudentCode}' bị trùng lặp trong danh sách thí sinh của môn thi.");
        }

        List<ExamCandidateSeedInput> sorted;
        if (examType == ExamType.EndOfCourse)
        {
            // FR-EX-010: Regular exam follows class/course-offering roster order (STT), tie-broken by StudentCode
            sorted = candidates
                .OrderBy(c => c.RosterOrderNumber)
                .ThenBy(c => c.StudentCode, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        else
        {
            // FR-EX-011 & 08_OPEN_DECISIONS.md L29: Retake / Improvement / Supplementary sorts by Vietnamese GivenName -> FamilyAndMiddleName -> StudentCode
            sorted = candidates
                .Select(c =>
                {
                    var (_, given, familyMiddle) = VietnameseNameParser.Parse(c.StudentFullName);
                    return (Candidate: c, GivenName: given, FamilyMiddle: familyMiddle);
                })
                .OrderBy(x => x.GivenName, Comparer<string>.Create((a, b) => VietnameseComparer.Compare(a, b, CompareOptions.IgnoreCase)))
                .ThenBy(x => x.FamilyMiddle, Comparer<string>.Create((a, b) => VietnameseComparer.Compare(a, b, CompareOptions.IgnoreCase)))
                .ThenBy(x => x.Candidate.StudentCode, StringComparer.OrdinalIgnoreCase)
                .Select(x => x.Candidate)
                .ToList();
        }

        var result = new List<OrderedCandidateSbdAssignment>(sorted.Count);
        for (int i = 0; i < sorted.Count; i++)
        {
            var c = sorted[i];
            int orderNo = startingOrderNumber + i;
            result.Add(new OrderedCandidateSbdAssignment(
                StudentId: c.StudentId,
                ClassId: c.ClassId,
                ClassCode: c.ClassCode,
                StudentCode: c.StudentCode,
                StudentFullName: c.StudentFullName,
                RosterOrderNumber: c.RosterOrderNumber,
                CandidateOrderNumber: orderNo,
                CandidateNumberSbd: FormatCandidateNumberSbd(orderNo),
                ComponentGradeBp: c.ComponentGradeBp,
                SourceApprovalSnapshotId: c.SourceApprovalSnapshotId));
        }

        return result;
    }

    /// <summary>
    /// Allocates already-ordered active candidates of a single class sequentially across the selected physical exam rooms
    /// without exceeding room capacity, without mixing classes, and without altering any candidate's SBD (FR-EX-005, FR-EX-008..010, DEC-ADR-020 #2).
    /// </summary>
    public static IReadOnlyList<RoomCandidateSliceResult> AllocateCandidatesSequentiallyToRooms(
        ExamFormat format,
        Guid expectedClassId,
        IReadOnlyList<(Guid StudentId, Guid ClassId, int CandidateOrderNumber)> activeOrderedCandidates,
        IReadOnlyList<PhysicalExamRoomSpec> selectedRooms)
    {
        Guard.Ensure(
            expectedClassId != Guid.Empty,
            "EXAM_ALLOCATION_CLASS_REQUIRED",
            "Thiếu định danh Lớp khi phân phòng tự động.");

        Guard.Ensure(
            activeOrderedCandidates is { Count: > 0 },
            "EXAM_ALLOCATION_NO_CANDIDATES",
            "Danh sách hiện không có thí sinh đủ điều kiện đang hiệu lực để xếp phòng thi.");

        foreach (var candidate in activeOrderedCandidates)
        {
            Guard.Ensure(
                candidate.ClassId == expectedClassId,
                "EXAM_MIXED_CLASSES_FORBIDDEN",
                "Không được phép trộn thí sinh của hai lớp khác nhau vào cùng một phòng thi (FR-EX-008, DEC-ADR-020 #2).");
        }

        // FR-EX-005: Essay (Tiểu luận) does NOT use physical exam rooms
        if (!format.RequiresPhysicalRoom())
        {
            Guard.Ensure(
                selectedRooms is null || selectedRooms.Count == 0,
                "EXAM_ESSAY_NO_PHYSICAL_ROOM",
                "Hình thức thi Tiểu luận không sử dụng phòng thi vật lý (FR-EX-005); vui lòng không chọn phòng thi.");

            return [];
        }

        Guard.Ensure(
            selectedRooms is { Count: > 0 },
            "EXAM_ROOMS_REQUIRED",
            $"Hình thức thi '{format.ToVietnamese()}' bắt buộc phải chọn ít nhất 1 phòng thi đang hoạt động (FR-EX-005).");

        var seenRoomIds = new HashSet<Guid>();
        foreach (var room in selectedRooms)
        {
            Guard.Ensure(
                room.ExamRoomId != Guid.Empty && seenRoomIds.Add(room.ExamRoomId),
                "EXAM_DUPLICATE_ROOM_SELECTED",
                $"Phòng thi '{room.RoomCode}' bị chọn trùng lặp trong cùng một ca thi.");

            Guard.Ensure(
                room.IsActive,
                "EXAM_ROOM_INACTIVE",
                $"Phòng thi '{room.RoomCode} – {room.RoomName}' hiện đang ngừng sử dụng, không thể xếp ca thi.");

            Guard.Ensure(
                room.Capacity > 0,
                "EXAM_ROOM_INVALID_CAPACITY",
                $"Sức chứa của phòng thi '{room.RoomCode}' phải lớn hơn 0.");
        }

        int totalCapacity = selectedRooms.Sum(r => r.Capacity);
        Guard.Ensure(
            totalCapacity >= activeOrderedCandidates.Count,
            "EXAM_INSUFFICIENT_ROOM_CAPACITY",
            $"Tổng sức chứa của {selectedRooms.Count} phòng đã chọn ({totalCapacity} chỗ) nhỏ hơn số lượng thí sinh đủ điều kiện cần xếp ({activeOrderedCandidates.Count} thí sinh). Không được xếp vượt sức chứa phòng (FR-EX-008).");

        // Ensure sequential order by CandidateOrderNumber (never random per FR-EX-009)
        var orderedIds = activeOrderedCandidates
            .OrderBy(c => c.CandidateOrderNumber)
            .Select(c => c.StudentId)
            .ToList();

        var allocations = new List<RoomCandidateSliceResult>(selectedRooms.Count);
        int cursor = 0;

        for (int roomIdx = 0; roomIdx < selectedRooms.Count; roomIdx++)
        {
            int remaining = orderedIds.Count - cursor;
            Guard.Ensure(
                remaining > 0,
                "EXAM_SURPLUS_EMPTY_ROOM",
                $"Số lượng {orderedIds.Count} thí sinh đã được xếp đủ vào {roomIdx} phòng đầu tiên; phòng '{selectedRooms[roomIdx].RoomCode}' bị dư không có thí sinh nào. Vui lòng bỏ bớt phòng thừa.");

            var room = selectedRooms[roomIdx];
            int takeCount = Math.Min(room.Capacity, remaining);
            var slice = orderedIds.GetRange(cursor, takeCount);
            cursor += takeCount;

            allocations.Add(new RoomCandidateSliceResult(
                RoomOrderNumber: roomIdx + 1,
                ExamRoomId: room.ExamRoomId,
                RoomCode: room.RoomCode,
                RoomName: room.RoomName,
                RoomCapacity: room.Capacity,
                ClassId: expectedClassId,
                AssignedStudentIds: slice));
        }

        return allocations;
    }
}
