using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Examination;
using QuanLyThi_ASET.Infrastructure.Persistence.Audit;
using QuanLyThi_ASET.Infrastructure.Security;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class TimeSecurityAndExamRuleTests
{
    [Fact]
    public void BusinessTime_Should_Convert_Utc_To_Vietnam_Time_And_Format_Correctly()
    {
        var utcTimestamp = new DateTimeOffset(2026, 12, 16, 18, 30, 0, TimeSpan.Zero);

        var vnTime = BusinessTime.ToBusinessTime(utcTimestamp);

        vnTime.Offset.Should().Be(TimeSpan.FromHours(7));
        BusinessTime.FormatDate(utcTimestamp).Should().Be("17/12/2026");
        BusinessTime.FormatTime(utcTimestamp).Should().Be("01:30");
        BusinessTime.FormatDateTime(utcTimestamp).Should().Be("17/12/2026 01:30");
    }

    [Theory]
    [InlineData(ExamFormat.Essay, false, false)]
    [InlineData(ExamFormat.MajorProject, true, false)]
    [InlineData(ExamFormat.Written, true, false)]
    [InlineData(ExamFormat.Practical, true, false)]
    [InlineData(ExamFormat.Combined, true, false)]
    [InlineData(ExamFormat.Oral, true, true)]
    public void ExamFormat_Should_Enforce_Confirmed_Room_And_Faculty_Presence_Rules(
        ExamFormat format,
        bool expectedRequiresRoom,
        bool expectedRequiresFacultyPresence)
    {
        format.RequiresPhysicalRoom().Should().Be(expectedRequiresRoom);
        format.RequiresFacultyLecturerPresence().Should().Be(expectedRequiresFacultyPresence);
    }

    [Fact]
    public void BcryptPasswordHasher_Should_Produce_Bcrypt_Hash_And_Verify_Correctly()
    {
        var hasher = new BcryptPasswordHasher<object>();
        var dummyUser = new object();

        var hash = hasher.HashPassword(dummyUser, "MatKhauAnToan123");

        hash.Should().StartWith("$2");
        hasher.VerifyHashedPassword(dummyUser, hash, "MatKhauAnToan123")
            .Should().Be(PasswordVerificationResult.Success);
        hasher.VerifyHashedPassword(dummyUser, hash, "SaiMatKhau")
            .Should().Be(PasswordVerificationResult.Failed);
    }

    [Fact]
    public void AuditService_SerializeSanitized_Should_Redact_Sensitive_Fields()
    {
        var payload = new
        {
            UserName = "gv_nguyenvana",
            Password = "PlainSecretPassword",
            PasswordHash = "$2a$12$secret",
            Token = "jwt-token",
            Status = "ACTIVE"
        };

        var json = AuditService.SerializeSanitized(payload);

        json.Should().NotBeNull();
        json.Should().Contain("gv_nguyenvana");
        json.Should().Contain("[REDACTED]");
        json.Should().NotContain("PlainSecretPassword");
        json.Should().NotContain("$2a$12$secret");
        json.Should().NotContain("jwt-token");
    }
}
