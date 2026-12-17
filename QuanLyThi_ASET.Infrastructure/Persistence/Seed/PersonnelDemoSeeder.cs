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
    public static readonly Guid DemoCustomClassEng1Id = Guid.Parse("22222222-2222-4222-8222-222222222211");
    public static readonly Guid DemoCustomClassEng2Id = Guid.Parse("22222222-2222-4222-8222-222222222212");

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

        // 1. Seed 3 Faculties using deterministic IDs aligned with Slice 1 demo scopes
        var facCntt = Faculty.Create(
            "K-CNTT",
            "Khoa Công nghệ thông tin và An toàn thông tin",
            "Đào tạo chuyên ngành CNTT, An toàn phần mềm và Kỹ thuật mật mã",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoFacultyCnttId);

        var facAnm = Faculty.Create(
            "K-ANM",
            "Khoa An ninh mạng và Phòng chống tội phạm sử dụng công nghệ cao",
            "Đào tạo nghiệp vụ an ninh mạng và điều tra số",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoFacultyAnNinhMangId);

        var facLlct = Faculty.Create(
            "K-LLCT",
            "Khoa Lý luận chính trị và Khoa học xã hội nhân văn",
            "Đào tạo khối kiến thức đại cương, chính trị và ngoại ngữ",
            now,
            "dev-demo-seeder",
            DemoFacultyLlctId);

        personnelDb.Faculties.AddRange(facCntt, facAnm, facLlct);

        // 2. Seed PLATOON and CUSTOM Classes
        var platoonB1 = SchoolClass.Create(
            "B1-D48",
            "Trung đội B1 - Khóa D48 Công nghệ thông tin",
            ClassType.Platoon,
            "Khóa D48",
            "Trung đội quản lý học viên chuyên ngành An toàn phần mềm",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoPlatoonB1D48Id);

        var platoonB2 = SchoolClass.Create(
            "B2-D48",
            "Trung đội B2 - Khóa D48 An ninh mạng",
            ClassType.Platoon,
            "Khóa D48",
            "Trung đội quản lý học viên chuyên ngành An ninh mạng",
            now,
            "dev-demo-seeder",
            IdentityCatalogAndDemoSeeder.DemoPlatoonB2D48Id);

        var customEng1 = SchoolClass.Create(
            "ANH-N1-D48",
            "Lớp Tiếng Anh chuyên ngành Nhóm 1 (Trình độ B1)",
            ClassType.Custom,
            "Khóa D48",
            "Nhóm giảng dạy ngoại ngữ ghép học viên từ B1-D48 và B2-D48",
            now,
            "dev-demo-seeder",
            DemoCustomClassEng1Id);

        var customEng2 = SchoolClass.Create(
            "ANH-N2-D48",
            "Lớp Tiếng Anh chuyên ngành Nhóm 2 (Trình độ A2)",
            ClassType.Custom,
            "Khóa D48",
            "Nhóm giảng dạy ngoại ngữ cơ bản",
            now,
            "dev-demo-seeder",
            DemoCustomClassEng2Id);

        personnelDb.Classes.AddRange(platoonB1, platoonB2, customEng1, customEng2);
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

        var staffHomeroomB1 = Staff.Create(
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

        var staffHomeroomB2 = Staff.Create(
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
            staffHomeroomB1,
            staffHomeroomB2,
            staffCoiThi);

        personnelDb.Lecturers.AddRange(
            Lecturer.Create(staffKhoaCntt.Id, facCntt.Id, "Tiến sĩ", "An toàn hệ thống thông tin", now, "dev-demo-seeder"),
            Lecturer.Create(staffGv01.Id, facCntt.Id, "Thạc sĩ", "Kỹ thuật phần mềm an toàn", now, "dev-demo-seeder"),
            Lecturer.Create(staffGv02.Id, facCntt.Id, "Thạc sĩ", "Cơ sở dữ liệu & Mật mã", now, "dev-demo-seeder"),
            Lecturer.Create(staffGvAnm.Id, facAnm.Id, "Tiến sĩ", "Phân tích mã độc & Điều tra số", now, "dev-demo-seeder"));

        // 4. Seed Homeroom Assignments
        personnelDb.HomeroomAssignments.AddRange(
            HomeroomAssignment.Assign(platoonB1.Id, staffHomeroomB1.Id, now.AddMonths(-3), "dev-demo-seeder", "Phân công chủ nhiệm đầu khóa D48"),
            HomeroomAssignment.Assign(platoonB2.Id, staffHomeroomB2.Id, now.AddMonths(-3), "dev-demo-seeder", "Phân công chủ nhiệm đầu khóa D48"));

        // 5. Seed Students across B1-D48 and B2-D48 + Custom English Classes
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
            ("HV480001", "Bùi Quốc An", new DateOnly(2006, 3, 15), Gender.Male, "Hà Nội", "hocvien01.demo@aset.edu.vn", platoonB1.Id, customEng1.Id, GetUserId("hocvien_01")),
            ("HV480002", "Nguyễn Hoàng Anh", new DateOnly(2006, 7, 22), Gender.Male, "Hải Phòng", "hoanganh48@aset.edu.vn", platoonB1.Id, customEng1.Id, null),
            ("HV480003", "Trần Thị Minh Châu", new DateOnly(2006, 11, 5), Gender.Female, "Nam Định", null, platoonB1.Id, customEng2.Id, null),
            ("HV480004", "Lê Văn Dũng", new DateOnly(2006, 1, 30), Gender.Male, "Thanh Hóa", null, platoonB1.Id, customEng2.Id, null),
            ("HV480005", "Phạm Tuấn Hùng", new DateOnly(2006, 8, 12), Gender.Male, "Nghệ An", "tuanhung48@aset.edu.vn", platoonB2.Id, customEng1.Id, null),
            ("HV480006", "Đỗ Thu Hương", new DateOnly(2006, 4, 18), Gender.Female, "Bắc Ninh", null, platoonB2.Id, customEng1.Id, null),
            ("HV480007", "Vũ Đức Long", new DateOnly(2006, 12, 9), Gender.Male, "Thái Bình", null, platoonB2.Id, customEng2.Id, null),
            ("HV480008", "Hoàng Minh Quân", new DateOnly(2006, 6, 27), Gender.Male, "Phú Thọ", "minhquan48@aset.edu.vn", platoonB2.Id, customEng2.Id, null)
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
                "Xếp lớp Tiếng Anh theo trình độ đầu vào"));

            personnelDb.StudentStatusHistories.Add(StudentStatusHistory.Create(
                student.Id,
                null,
                StudentStatus.Studying,
                DateOnly.FromDateTime(enrollDate.DateTime),
                "Tiếp nhận nhập học khóa D48",
                enrollDate,
                "dev-demo-seeder"));
        }

        await personnelDb.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded Development-only [Personnel] demo data (3 Faculties, 4 Classes, 7 Staff, 4 Lecturers, 8 Students).");
    }
}
