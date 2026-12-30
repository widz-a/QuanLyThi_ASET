using System.Diagnostics;
using FluentAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuanLyThi_ASET.Application.Common;
using QuanLyThi_ASET.Application.Features.Academic;
using QuanLyThi_ASET.Application.Features.Personnel;
using QuanLyThi_ASET.Domain.Academic;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Personnel;
using QuanLyThi_ASET.Infrastructure.Persistence.Academic;
using QuanLyThi_ASET.IntegrationTests.Support;

namespace QuanLyThi_ASET.IntegrationTests;

/// <summary>
/// Two officers saving timetable slots at the same moment on a real SQL Server (FR-TT-005).
/// Each race is made deterministic by holding a database lock until every command is known to be waiting,
/// so the outcome never depends on how fast the machine is.
/// </summary>
public sealed class ScheduleConflictRaceIntegrationTests(ScheduleRaceFixture fixture) : IClassFixture<ScheduleRaceFixture>
{
    private const string BusyMessage = "Có người đang xếp lịch ngày này, vui lòng thử lại";

    private static readonly DateOnly Monday = new(2026, 10, 5);
    private static readonly DateOnly Tuesday = Monday.AddDays(1);

    public enum SharedResource
    {
        Room,
        Lecturer,
        Class
    }

    // ----- Same slot saved at the same moment: exactly one is kept -----

    [Theory]
    [InlineData(SharedResource.Room, ScheduleConflictKind.RoomConflict)]
    [InlineData(SharedResource.Lecturer, ScheduleConflictKind.LecturerConflict)]
    [InlineData(SharedResource.Class, ScheduleConflictKind.ClassConflict)]
    public async Task Overlapping_Creates_At_The_Same_Moment_Should_Keep_Exactly_One(
        SharedResource shared,
        ScheduleConflictKind expectedKind)
    {
        var first = await fixture.OpenCourseAsync();
        var second = shared switch
        {
            SharedResource.Lecturer => await fixture.OpenCourseAsync(lecturerId: first.LecturerId),
            SharedResource.Class => await fixture.OpenCourseAsync(classId: first.ClassId, classCode: first.ClassCode),
            _ => (await fixture.OpenCourseAsync()) with { Room = first.Room }
        };

        var outcomes = await SaveTogetherAsync(
            () => CreateAsync(first, Monday, 1, 4),
            () => CreateAsync(second, Monday, 3, 6));

        var firstWon = outcomes[0] is null;
        var winner = firstWon ? first : second;
        ShouldKeepOnlyOne(outcomes, winner, firstWon ? "tiết 1–4" : "tiết 3–6");
        (await GetActiveLessonsAsync(first, second)).Should().ContainSingle()
            .Which.CourseOfferingId.Should().Be(winner.Id);

        // The refused officer sees the same kind of conflict the pre-save check reports.
        var loser = firstWon ? second : first;
        var preview = await fixture.SendAsync(new CheckScheduledLessonConflictsQuery(
            loser.Id, Monday, 3, 4, loser.LecturerId, [], loser.Room));
        preview.Should().ContainSingle().Which.Kind.Should().Be(expectedKind);
    }

    [Fact]
    public async Task Ten_Creates_For_One_Room_At_The_Same_Moment_Should_Keep_Exactly_One()
    {
        var first = await fixture.OpenCourseAsync();
        var courses = new List<ScheduleCourse> { first };
        for (var i = 1; i < 10; i++)
        {
            courses.Add((await fixture.OpenCourseAsync()) with { Room = first.Room });
        }

        var outcomes = await SaveTogetherAsync(courses
            .Select(course => (Func<Task>)(() => CreateAsync(course, Monday, 1, 4)))
            .ToArray());

        var winner = courses[Array.IndexOf(outcomes, null)];
        ShouldKeepOnlyOne(outcomes, winner, "tiết 1–4");
        (await GetActiveLessonsAsync([.. courses])).Should().ContainSingle();
    }

    [Fact]
    public async Task Move_And_Create_Into_The_Same_Slot_At_The_Same_Moment_Should_Keep_Exactly_One()
    {
        var moving = await fixture.OpenCourseAsync();
        var creating = (await fixture.OpenCourseAsync()) with { Room = moving.Room };
        var movingLessonId = await CreateAsync(moving, Tuesday, 1, 4);

        var outcomes = await SaveTogetherAsync(
            () => MoveAsync(moving, movingLessonId, Monday, 1, 4),
            () => CreateAsync(creating, Monday, 1, 4));

        ShouldKeepOnlyOne(outcomes, outcomes[0] is null ? moving : creating, "tiết 1–4");
        (await GetActiveLessonsAsync(moving, creating)).Where(l => l.LessonDate == Monday).Should().ContainSingle();
    }

    [Fact]
    public async Task MakeUp_And_Create_Into_The_Same_Slot_At_The_Same_Moment_Should_Keep_Exactly_One()
    {
        var makingUp = await fixture.OpenCourseAsync();
        var creating = (await fixture.OpenCourseAsync()) with { Room = makingUp.Room };
        var originalId = await CreateAsync(makingUp, Tuesday, 1, 4);

        var outcomes = await SaveTogetherAsync(
            () => MakeUpAsync(makingUp, originalId, Monday, 1, 4),
            () => CreateAsync(creating, Monday, 1, 4));

        var makeUpWon = outcomes[0] is null;
        ShouldKeepOnlyOne(outcomes, makeUpWon ? makingUp : creating, "tiết 1–4");
        (await GetActiveLessonsAsync(makingUp, creating)).Where(l => l.LessonDate == Monday).Should().ContainSingle();
        (await GetLessonAsync(originalId)).Status.Should().Be(
            makeUpWon ? ScheduledLessonStatus.RescheduledOut : ScheduledLessonStatus.Scheduled,
            "a refused make-up must leave the original lesson in place");
    }

    // ----- The lesson changed while its editor was waiting -----

    [Fact]
    public async Task Two_Edits_Of_One_Lesson_At_The_Same_Moment_Should_Ask_The_Second_Officer_To_Reload()
    {
        var course = await fixture.OpenCourseAsync();
        var lessonId = await CreateAsync(course, Monday, 1, 4);

        var outcomes = await SaveTogetherAsync(
            () => MoveAsync(course, lessonId, Monday, 5, 6),
            () => MoveAsync(course, lessonId, Monday, 7, 8));

        outcomes.Should().ContainSingle(e => e == null);
        outcomes.OfType<ConcurrencyAppException>().Should().ContainSingle()
            .Which.Message.Should().Contain("tải lại");
        (await GetLessonAsync(lessonId)).StartPeriod.Should().Be(
            outcomes[0] is null ? 5 : 7,
            "the second officer must not overwrite the first one");
    }

    [Fact]
    public async Task Edit_Of_A_Lesson_Cancelled_While_Waiting_Should_Ask_To_Reload()
    {
        var course = await fixture.OpenCourseAsync();
        var lessonId = await CreateAsync(course, Monday, 1, 4);

        Task<Exception?> edit;
        await using (await fixture.HoldDatesAsync(Monday))
        {
            edit = CaptureAsync(() => MoveAsync(course, lessonId, Tuesday, 1, 4));
            await fixture.WaitForBlockedCommandsAsync(1);
            await fixture.SendAsync(new CancelScheduledLessonCommand(lessonId, "Nghỉ lễ"));
        }

        (await edit).Should().BeOfType<ConcurrencyAppException>().Which.Message.Should().Contain("tải lại");
        var lesson = await GetLessonAsync(lessonId);
        lesson.Status.Should().Be(ScheduledLessonStatus.Cancelled);
        lesson.LessonDate.Should().Be(Monday);
    }

    // ----- Waiting for a day -----

    /// <summary>All writes wait side by side, so the whole test takes one lock timeout instead of five.</summary>
    [Fact]
    public async Task Every_Kind_Of_Write_Should_Report_The_Busy_Day_When_The_Wait_Runs_Out()
    {
        var creating = await fixture.OpenCourseAsync();
        var repeating = await fixture.OpenCourseAsync();
        var movingIn = await fixture.OpenCourseAsync();
        var movingAway = await fixture.OpenCourseAsync();
        var makingUp = await fixture.OpenCourseAsync();
        var movingInLessonId = await CreateAsync(movingIn, Tuesday, 1, 4);
        var movingAwayLessonId = await CreateAsync(movingAway, Monday, 1, 4);
        var originalId = await CreateAsync(makingUp, Tuesday, 1, 4);

        var writes = new Dictionary<string, Task<Exception?>>();
        await using (await fixture.HoldDatesAsync(Monday))
        {
            writes["create"] = CaptureAsync(() => CreateAsync(creating, Monday, 1, 4));
            writes["repeat weekly, busy on the last week"] = CaptureAsync(() => CreateAsync(repeating, Monday.AddDays(-14), 1, 4, weeks: 3));
            writes["move to the busy day"] = CaptureAsync(() => MoveAsync(movingIn, movingInLessonId, Monday, 1, 4));
            writes["move away from the busy day"] = CaptureAsync(() => MoveAsync(movingAway, movingAwayLessonId, Tuesday, 1, 4));
            writes["make up on the busy day"] = CaptureAsync(() => MakeUpAsync(makingUp, originalId, Monday, 1, 4));
            await Task.WhenAll(writes.Values);
        }

        foreach (var (name, write) in writes)
        {
            (await write).Should().BeOfType<ConcurrencyAppException>(name).Which.Message.Should().Contain(BusyMessage);
        }

        (await GetActiveLessonsAsync(creating, repeating)).Should().BeEmpty();
        (await GetLessonAsync(movingInLessonId)).LessonDate.Should().Be(Tuesday);
        (await GetLessonAsync(movingAwayLessonId)).LessonDate.Should().Be(Monday);
        (await GetLessonAsync(originalId)).Status.Should().Be(ScheduledLessonStatus.Scheduled);
    }

    [Fact]
    public async Task Create_On_Another_Day_Should_Not_Wait()
    {
        var course = await fixture.OpenCourseAsync();

        await using (await fixture.HoldDatesAsync(Monday))
        {
            var elapsed = Stopwatch.StartNew();
            await CreateAsync(course, Tuesday, 1, 4);
            elapsed.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public async Task Lessons_Swapping_Days_At_The_Same_Moment_Should_Both_Be_Saved_Without_Deadlock()
    {
        var first = await fixture.OpenCourseAsync();
        var second = await fixture.OpenCourseAsync();
        var firstLessonId = await CreateAsync(first, Monday, 1, 4);
        var secondLessonId = await CreateAsync(second, Tuesday, 1, 4);

        Task<Exception?> firstMove, secondMove;
        await using (await fixture.HoldDatesAsync(Monday))
        {
            firstMove = CaptureAsync(() => MoveAsync(first, firstLessonId, Tuesday, 1, 4));
            await fixture.WaitForBlockedCommandsAsync(1);
            secondMove = CaptureAsync(() => MoveAsync(second, secondLessonId, Monday, 1, 4));
            await fixture.WaitForBlockedCommandsAsync(2);
        }

        (await firstMove).Should().BeNull();
        (await secondMove).Should().BeNull();
        (await GetLessonAsync(firstLessonId)).LessonDate.Should().Be(Tuesday);
        (await GetLessonAsync(secondLessonId)).LessonDate.Should().Be(Monday);
    }

    // ----- Helpers -----

    /// <summary>
    /// Blocks every write to ScheduledLessons until all commands have started and are waiting, then lets them go.
    /// Without a guard, every command has already passed its conflict check by then.
    /// </summary>
    private async Task<Exception?[]> SaveTogetherAsync(params Func<Task>[] commands)
    {
        Task<Exception?>[] running;
        await using (await fixture.HoldLessonWritesAsync())
        {
            running = commands.Select(CaptureAsync).ToArray();
            await fixture.WaitForBlockedCommandsAsync(commands.Length);
        }

        return await Task.WhenAll(running);
    }

    private static async Task<Exception?> CaptureAsync(Func<Task> command)
    {
        try
        {
            await command();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static void ShouldKeepOnlyOne(Exception?[] outcomes, ScheduleCourse winner, string winnerPeriods)
    {
        outcomes.Count(e => e is null).Should().Be(1, "only one of the overlapping lessons may be saved");
        foreach (var refused in outcomes.Where(e => e is not null))
        {
            var conflict = refused.Should().BeOfType<DomainException>().Subject;
            conflict.ErrorCode.Should().Be("SCHEDULE_CONFLICT_DETECTED");
            conflict.Message.Should().Contain(winner.Code)
                .And.Contain(winner.ClassCode)
                .And.Contain($"{Monday:dd/MM/yyyy}")
                .And.Contain(winnerPeriods);
        }
    }

    private async Task<Guid> CreateAsync(ScheduleCourse course, DateOnly date, int start, int end, int weeks = 1)
        => (await fixture.SendAsync(new CreateScheduledLessonCommand(
            course.Id, date, start, end, course.LecturerId, [], course.Room, "Nội dung buổi học", RepeatWeeksCount: weeks)))[0];

    private Task MoveAsync(ScheduleCourse course, Guid lessonId, DateOnly date, int start, int end)
        => fixture.SendAsync(new UpdateScheduledLessonCommand(
            lessonId, date, start, end, ScheduledLessonKind.Regular, course.LecturerId, [], course.Room,
            "Nội dung buổi học", false, null, "Đổi lịch"));

    private Task MakeUpAsync(ScheduleCourse course, Guid originalId, DateOnly date, int start, int end)
        => fixture.SendAsync(new CreateMakeUpScheduledLessonCommand(
            course.Id, originalId, true, date, start, end, course.LecturerId, [], course.Room,
            "Học bù", false, null, "Học bù buổi nghỉ"));

    private async Task<List<ScheduledLesson>> GetActiveLessonsAsync(params ScheduleCourse[] courses)
    {
        var ids = courses.Select(c => c.Id).ToList();
        await using var scope = fixture.Accounts.Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AcademicDbContext>().ScheduledLessons
            .AsNoTracking()
            .Where(l => ids.Contains(l.CourseOfferingId) && l.Status == ScheduledLessonStatus.Scheduled)
            .ToListAsync();
    }

    private async Task<ScheduledLesson> GetLessonAsync(Guid id)
    {
        await using var scope = fixture.Accounts.Provider.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AcademicDbContext>().ScheduledLessons
            .AsNoTracking()
            .SingleAsync(l => l.Id == id);
    }
}

public sealed record ScheduleCourse(Guid Id, string Code, Guid ClassId, string ClassCode, Guid LecturerId, string Room);

/// <summary>
/// The account fixture plus one semester; every test opens its own courses, so tests never share a slot.
/// </summary>
public sealed class ScheduleRaceFixture : IAsyncLifetime
{
    private int _counter;
    private Guid _facultyId;
    private Guid _semesterId;

    public AccountAuthorizationFixture Accounts { get; } = new();

    public async Task InitializeAsync()
    {
        await Accounts.InitializeAsync();
        _facultyId = await SendAsync(new CreateFacultyCommand("K-LICH", "Khoa Xếp lịch", null));
        var yearId = await SendAsync(new CreateAcademicYearCommand(
            "2026-2027", "Năm học 2026 - 2027", new DateOnly(2026, 8, 15), new DateOnly(2027, 7, 31), IsCurrent: true));
        _semesterId = await SendAsync(new CreateSemesterCommand(
            yearId, "2026-2027-HK1", "Học kỳ 1", 1, new DateOnly(2026, 9, 1), new DateOnly(2027, 1, 15), IsCurrent: true));
    }

    public Task DisposeAsync() => Accounts.DisposeAsync();

    public Task SendAsync(MediatR.IRequest request) => Accounts.SendAsync(Accounts.AcademicAffairs, request);

    public Task<TResponse> SendAsync<TResponse>(MediatR.IRequest<TResponse> request)
        => Accounts.SendAsync(Accounts.AcademicAffairs, request);

    public async Task<ScheduleCourse> OpenCourseAsync(Guid? lecturerId = null, Guid? classId = null, string? classCode = null)
    {
        var number = Interlocked.Increment(ref _counter);
        lecturerId ??= await SendAsync(new CreateLecturerCommand(
            $"GV-LICH-{number:D3}", $"Giảng viên {number}", Gender.Male, null, null, null,
            _facultyId, "Giảng viên", null, null, null));
        if (classId is null)
        {
            classCode = $"LOP-{number:D3}";
            classId = await Accounts.SendAsync(Accounts.StudentAffairs, new CreateClassCommand(
                classCode, $"Lớp {number}", ClassType.Platoon, "D48", null));
        }

        var subjectId = await SendAsync(new CreateSubjectCommand($"MON-{number:D3}", $"Môn {number}", _facultyId, false, null));
        var code = $"HP-LICH-{number:D3}";
        var id = await SendAsync(new OpenCourseOfferingCommand(code, _semesterId, subjectId, classId.Value, lecturerId.Value, []));
        return new ScheduleCourse(id, code, classId.Value, classCode!, lecturerId.Value, $"P.{number:D3}");
    }

    /// <summary>Reads still work (read committed snapshot); inserts and updates of lessons wait.</summary>
    public Task<IAsyncDisposable> HoldLessonWritesAsync()
        => HoldAsync("SELECT TOP (0) 1 FROM [Academic].[ScheduledLessons] WITH (TABLOCKX, HOLDLOCK);");

    /// <summary>Stands in for another officer who is still saving lessons on these dates.</summary>
    public Task<IAsyncDisposable> HoldDatesAsync(params DateOnly[] dates)
        => HoldAsync(string.Concat(dates.Select(date =>
            $"EXEC sp_getapplock @Resource = N'TeachingSchedule:{date:yyyy-MM-dd}', @LockMode = 'Exclusive', @LockOwner = 'Transaction';")));

    public async Task WaitForBlockedCommandsAsync(int count)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE database_id = DB_ID() AND blocking_session_id <> 0;";

        var waited = Stopwatch.StartNew();
        int blocked;
        while ((blocked = (int)(await command.ExecuteScalarAsync())!) < count)
        {
            waited.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(8), $"{count} commands should be waiting, found {blocked}");
            await Task.Delay(50);
        }
    }

    private async Task<IAsyncDisposable> HoldAsync(string sql)
    {
        var connection = await OpenConnectionAsync();
        var transaction = (SqlTransaction)await connection.BeginTransactionAsync();
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
        return new HeldLock(connection, transaction);
    }

    private async Task<SqlConnection> OpenConnectionAsync()
    {
        await using var scope = Accounts.Provider.CreateAsyncScope();
        var connection = new SqlConnection(
            scope.ServiceProvider.GetRequiredService<AcademicDbContext>().Database.GetConnectionString());
        await connection.OpenAsync();
        return connection;
    }

    private sealed class HeldLock(SqlConnection connection, SqlTransaction transaction) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await transaction.DisposeAsync();
            await connection.DisposeAsync();
        }
    }
}
