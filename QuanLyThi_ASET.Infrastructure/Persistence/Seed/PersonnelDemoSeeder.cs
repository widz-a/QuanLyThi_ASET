using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QuanLyThi_ASET.Domain.Identity;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Identity;
using QuanLyThi_ASET.Infrastructure.Persistence.Personnel;

namespace QuanLyThi_ASET.Infrastructure.Persistence.Seed;

/// <summary>
/// Development-ONLY seeder for Slice 2 ([Personnel] schema: Faculties, Staff, Lecturers, PLATOON & CUSTOM Classes,
/// Students, ClassMemberships, StudentStatusHistories, and HomeroomAssignments).
/// Never runs in Production (05_TECHNICAL_ARCHITECTURE.md Section 11, 06_IMPLEMENTATION_PLAN.md Section 5).
/// </summary>
public static class PersonnelDemoSeeder
{
    public static readonly Guid DemoFacultyLlctId = Guid.Parse("11111111-1111-4111-8111-111111111103");
    public static readonly Guid DemoFacultyK2Id = Guid.Parse("11111111-1111-4111-8111-111111111104");
    public static readonly Guid DemoFacultyK3Id = Guid.Parse("11111111-1111-4111-8111-111111111105");
    public static readonly Guid DemoFacultyK5Id = Guid.Parse("11111111-1111-4111-8111-111111111107");
    private static readonly Guid DemoFacultyK6Id = Guid.Parse("11111111-1111-4111-8111-111111111108");
    private static readonly Guid DemoFacultyK8Id = Guid.Parse("11111111-1111-4111-8111-111111111109");
    private static readonly Guid DemoFacultyK9Id = Guid.Parse("11111111-1111-4111-8111-111111111110");
    private static readonly Guid DemoFacultyK10Id = Guid.Parse("11111111-1111-4111-8111-111111111111");
    private static readonly Guid DemoFacultyK11Id = Guid.Parse("11111111-1111-4111-8111-111111111112");
    public static readonly Guid DemoCustomClassNgoaiNguN1Id = Guid.Parse("22222222-2222-4222-8222-222222222211");
    public static readonly Guid DemoCustomClassNgoaiNguN2Id = Guid.Parse("22222222-2222-4222-8222-222222222212");

    public static async Task SeedDevelopmentPersonnelAsync(
        PersonnelDbContext personnelDb,
        IdentityDbContext identityDb,
        IHostEnvironment environment,
        IConfiguration configuration,
        DateTimeOffset now,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        if (!environment.IsDevelopment()
            || environment.IsProduction()
            || !configuration.GetValue("Seed:EnableDevelopmentDemoAccounts", false))
        {
            return;
        }

        // Idempotency check: skip if demo faculties already seeded
        if (await personnelDb.Faculties.IgnoreQueryFilters().AnyAsync(cancellationToken))
        {
            return;
        }

        // 1. Seed the faculty catalog from the Development workbook using deterministic IDs.
        var facultySpecs = new (string Code, string Name, Guid Id)[]
        {
            ("K1", "Khoa Lý luận chính trị, Khoa học xã hội và nhân văn", DemoFacultyLlctId),
            ("K2", "Khoa Luật", DemoFacultyK2Id),
            ("K3", "Khoa Nghiệp vụ cơ bản", DemoFacultyK3Id),
            ("K4", "Khoa Khoa học cơ bản và Ngoại ngữ", IdentityCatalogAndDemoSeeder.DemoFacultyK4Id),
            ("K5", "Khoa Quân sự, Võ thuật và Thể dục thể thao", DemoFacultyK5Id),
            ("K6", "Khoa Mật mã", DemoFacultyK6Id),
            ("K7", "Khoa Công nghệ và An toàn thông tin", IdentityCatalogAndDemoSeeder.DemoFacultyK7Id),
            ("K8", "Khoa Điện tử viễn thông và Kỹ thuật nghiệp vụ", DemoFacultyK8Id),
            ("K9", "Khoa Hồ sơ - Lưu trữ", DemoFacultyK9Id),
            ("K10", "Khoa Hậu cần", DemoFacultyK10Id),
            ("K11", "Khoa Y dược", DemoFacultyK11Id),
            ("K12", "Khoa Tác chiến không gian mạng", IdentityCatalogAndDemoSeeder.DemoFacultyK12Id)
        };
        var faculties = facultySpecs.ToDictionary(
            spec => spec.Code,
            spec => Faculty.Create(spec.Code, spec.Name, null, now, "dev-demo-seeder", spec.Id),
            StringComparer.OrdinalIgnoreCase);
        var facCntt = faculties["K12"];
        var facAnm = faculties["K7"];
        var facLlct = faculties["K1"];
        var facK4 = faculties["K4"];
        personnelDb.Faculties.AddRange(faculties.Values);

        // 2. Seed PLATOON and CUSTOM Classes
        var platoonB8 = SchoolClass.Create(
            "B8-D14",
            "Trung đội B8 - Khóa D14",
            ClassType.Platoon,
            "Khóa D14",
            "Trung đội quản lý học viên khóa D14",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoPlatoonB8D14Id);

        var platoonB7 = SchoolClass.Create(
            "B7-D14",
            "Trung đội B7 - Khóa D14",
            ClassType.Platoon,
            "Khóa D14",
            "Trung đội quản lý học viên khóa D14",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoPlatoonB7D14Id);

        var customNgoaiNguN1 = SchoolClass.Create(
            "NN1-N1-D14",
            "Lớp ghép Ngoại ngữ 1 Nhóm 1",
            ClassType.Custom,
            "Khóa D14",
            "Nhóm học phần ghép học viên từ B7-D14 và B8-D14",
            now,
            "dev-demo-seeder",
            DemoCustomClassNgoaiNguN1Id);

        var customNgoaiNguN2 = SchoolClass.Create(
            "NN1-N2-D14",
            "Lớp ghép Ngoại ngữ 1 Nhóm 2",
            ClassType.Custom,
            "Khóa D14",
            "Nhóm học phần ghép",
            now,
            "dev-demo-seeder",
            DemoCustomClassNgoaiNguN2Id);

        personnelDb.Classes.AddRange(platoonB8, platoonB7, customNgoaiNguN1, customNgoaiNguN2);
        await personnelDb.SaveChangesAsync(cancellationToken);

        // Lookup demo Identity accounts from Slice 1
        var demoUsers = await identityDb.Users
            .AsNoTracking()
            .ToDictionaryAsync(u => u.UserName!, StringComparer.OrdinalIgnoreCase, cancellationToken);

        Guid? GetUserId(string userName) => demoUsers.TryGetValue(userName, out var u) ? u.Id : null;

        // 3. Seed Staff & Lecturers
        var staffKhoaCntt = Staff.Create(
            "CB-KHOA-01",
            "Vũ Minh Tuấn",
            Gender.Male,
            new DateOnly(1979, 5, 14),
            "khoacntt.demo@aset.edu.vn",
            "0912000101",
            facCntt.Name,
            "Trưởng khoa",
            facCntt.Id,
            GetUserId("khoa_cntt"),
            now,
            "dev-demo-seeder");

        var staffGv01 = Staff.Create(
            "GV-CNTT-01",
            "Đặng Quốc Bảo",
            Gender.Male,
            new DateOnly(1986, 9, 20),
            "giangvien01.demo@aset.edu.vn",
            "0912000102",
            facCntt.Name,
            "Giảng viên chính",
            facCntt.Id,
            GetUserId("giangvien_01"),
            now,
            "dev-demo-seeder");

        var staffGv02 = Staff.Create(
            "GV-CNTT-02",
            "Nguyễn Thị Thu Hà",
            Gender.Female,
            new DateOnly(1990, 3, 8),
            "thuha.cntt@aset.edu.vn",
            "0912000103",
            facCntt.Name,
            "Giảng viên",
            facCntt.Id,
            null,
            now,
            "dev-demo-seeder");

        var staffGvAnm = Staff.Create(
            "GV-ANM-01",
            "Trần Hải Đăng",
            Gender.Male,
            new DateOnly(1985, 11, 2),
            "haidang.anm@aset.edu.vn",
            "0912000104",
            facAnm.Name,
            "Giảng viên chính",
            facAnm.Id,
            null,
            now,
            "dev-demo-seeder");

        var staffKhoaK4 = Staff.Create(
            "CB-KHOA-K4-01",
            "Nguyễn Minh Trang",
            Gender.Female,
            new DateOnly(1984, 6, 12),
            "khoak4.demo@aset.edu.vn",
            "0912000105",
            facK4.Name,
            "Trưởng khoa",
            facK4.Id,
            GetUserId("khoa_k4"),
            now,
            "dev-demo-seeder");

        var staffHomeroomB8 = Staff.Create(
            "CB-CN-01",
            "Hoàng Văn Kiên",
            Gender.Male,
            new DateOnly(1988, 7, 19),
            "chunhiem.b1@aset.edu.vn",
            "0912000201",
            "Phòng Quản lý học viên",
            "Cán bộ Chủ nhiệm trung đội",
            null,
            GetUserId("chunhiem_b1"),
            now,
            "dev-demo-seeder");

        var staffHomeroomB7 = Staff.Create(
            "CB-CN-02",
            "Lê Thanh Tùng",
            Gender.Male,
            new DateOnly(1989, 2, 11),
            "thanhtung.pqlhv@aset.edu.vn",
            "0912000202",
            "Phòng Quản lý học viên",
            "Cán bộ Chủ nhiệm trung đội",
            null,
            null,
            now,
            "dev-demo-seeder");

        var staffCoiThi = Staff.Create(
            "CB-CT-01",
            "Ngô Xuân Phúc",
            Gender.Male,
            new DateOnly(1991, 10, 25),
            "coithi01.demo@aset.edu.vn",
            "0912000301",
            "Phòng Quản lý học viên",
            "Cán bộ coi thi",
            null,
            GetUserId("coithi_01"),
            now,
            "dev-demo-seeder");

        personnelDb.Staff.AddRange(
            staffKhoaCntt,
            staffGv01,
            staffGv02,
            staffGvAnm,
            staffKhoaK4,
            staffHomeroomB8,
            staffHomeroomB7,
            staffCoiThi);

        personnelDb.Lecturers.AddRange(
            Lecturer.Create(staffKhoaCntt.Id, facCntt.Id, "Tiến sĩ", "An toàn hệ thống thông tin", now, "dev-demo-seeder"),
            Lecturer.Create(staffGv01.Id, facCntt.Id, "Thạc sĩ", "Kỹ thuật phần mềm an toàn", now, "dev-demo-seeder"),
            Lecturer.Create(staffGv02.Id, facCntt.Id, "Thạc sĩ", "Cơ sở dữ liệu & Mật mã", now, "dev-demo-seeder"),
            Lecturer.Create(staffGvAnm.Id, facAnm.Id, "Tiến sĩ", "Phân tích mã độc & Điều tra số", now, "dev-demo-seeder"),
            Lecturer.Create(staffKhoaK4.Id, facK4.Id, "Thạc sĩ", "Ngoại ngữ", now, "dev-demo-seeder"));

        // 4. Seed Homeroom Assignments
        personnelDb.HomeroomAssignments.AddRange(
            HomeroomAssignment.Assign(platoonB8.Id, staffHomeroomB8.Id, now.AddMonths(-3), "dev-demo-seeder", "Phân công chủ nhiệm đầu khóa D14"),
            HomeroomAssignment.Assign(platoonB7.Id, staffHomeroomB7.Id, now.AddMonths(-3), "dev-demo-seeder", "Phân công chủ nhiệm đầu khóa D14"));

        // 5. Seed Students across B8-D14 and B7-D14 + Custom subject groups
        var studentSpecs = new (
            string Code,
            string FullName,
            DateOnly Dob,
            Gender Gender,
            string Hometown,
            string? Email,
            Guid PlatoonId,
            Guid CustomClassId,
            Guid? LinkedUserId)[]
        {
            ("HV140001", "Bùi Quốc An", new DateOnly(2006, 3, 15), Gender.Male, "Hà Nội", "hocvien01.demo@aset.edu.vn", platoonB8.Id, customNgoaiNguN1.Id, GetUserId("hocvien_01")),
            ("HV140002", "Nguyễn Hoàng Anh", new DateOnly(2006, 7, 22), Gender.Male, "Hải Phòng", "hoanganh14@aset.edu.vn", platoonB8.Id, customNgoaiNguN1.Id, null),
            ("HV140003", "Trần Thị Minh Châu", new DateOnly(2006, 11, 5), Gender.Female, "Nam Định", null, platoonB8.Id, customNgoaiNguN2.Id, null),
            ("HV140004", "Lê Văn Dũng", new DateOnly(2006, 1, 30), Gender.Male, "Thanh Hóa", null, platoonB8.Id, customNgoaiNguN2.Id, null),
            ("HV140005", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 12), Gender.Male, "Nghệ An", "tuanhung14@aset.edu.vn", platoonB7.Id, customNgoaiNguN1.Id, null),
            ("HV140006", "Đỗ Thu Hương", new DateOnly(2006, 4, 18), Gender.Female, "Bắc Ninh", null, platoonB7.Id, customNgoaiNguN1.Id, null),
            ("HV140007", "Vũ Đức Long", new DateOnly(2006, 12, 9), Gender.Male, "Thái Bình", null, platoonB7.Id, customNgoaiNguN2.Id, null),
            ("HV140008", "Hoàng Minh Quân", new DateOnly(2006, 6, 27), Gender.Male, "Phú Thọ", "minhquan14@aset.edu.vn", platoonB7.Id, customNgoaiNguN2.Id, null)
        };

        var enrollDate = now.AddMonths(-3);
        foreach (var sp in studentSpecs)
        {
            var student = Student.Create(
                sp.Code,
                sp.FullName,
                sp.Dob,
                sp.Gender,
                sp.Hometown,
                null,
                sp.Email,
                sp.PlatoonId,
                StudentStatus.Studying,
                sp.LinkedUserId,
                enrollDate,
                "dev-demo-seeder");

            personnelDb.Students.Add(student);

            personnelDb.ClassMemberships.Add(ClassMembership.Enroll(
                student.Id,
                sp.PlatoonId,
                ClassType.Platoon,
                enrollDate,
                "dev-demo-seeder",
                "Nhập học phân biên chế trung đội"));

            personnelDb.ClassMemberships.Add(ClassMembership.Enroll(
                student.Id,
                sp.CustomClassId,
                ClassType.Custom,
                enrollDate.AddDays(7),
                "dev-demo-seeder",
                "Xếp lớp ghép môn Ngoại ngữ 1"));

            personnelDb.StudentStatusHistories.Add(StudentStatusHistory.Create(
                student.Id,
                null,
                StudentStatus.Studying,
                DateOnly.FromDateTime(enrollDate.DateTime),
                "Tiếp nhận nhập học khóa D14",
                enrollDate,
                "dev-demo-seeder"));
        }

        await personnelDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only [Personnel] demo data ({FacultyCount} Faculties, 4 Classes, 8 Staff, 5 Lecturers, 8 Students).", faculties.Count);
    }
}
