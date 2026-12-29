using FluentAssertions;
using QuanLyThi_ASET.Domain.Common;
using QuanLyThi_ASET.Domain.Grade;

namespace QuanLyThi_ASET.UnitTests.Domain;

public sealed class GradeCalculatorTests
{
    [Theory]
    [InlineData(0.00, 0.0)]
    [InlineData(7.00, 7.0)]
    [InlineData(7.24, 7.0)]
    [InlineData(7.249, 7.0)]
    [InlineData(7.25, 7.5)]
    [InlineData(7.50, 7.5)]
    [InlineData(7.74, 7.5)]
    [InlineData(7.749, 7.5)]
    [InlineData(7.75, 8.0)]
    [InlineData(7.99, 8.0)]
    [InlineData(10.00, 10.0)]
    public void RoundToHalfStep_Should_Follow_Confirmed_Srs_Boundaries(decimal raw, decimal expected)
    {
        var rounded = GradeCalculator.RoundToHalfStep(raw);
        rounded.Should().Be(expected);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(10.01)]
    public void ValidateRange_Should_Throw_DomainException_When_Score_Outside_0_To_10(decimal invalidScore)
    {
        var act = () => GradeCalculator.ValidateRange(invalidScore);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_OUT_OF_RANGE");
    }

    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.5, true)]
    [InlineData(6.50, true)]
    [InlineData(10.0, true)]
    [InlineData(7.25, false)]
    [InlineData(7.3, false)]
    [InlineData(8.1, false)]
    public void IsHalfStepMultiple_Should_Accept_Only_Exact_Multiples_Of_Zero_Point_Five(decimal input, bool expected)
    {
        GradeCalculator.IsHalfStepMultiple(input).Should().Be(expected);
    }

    [Theory]
    [InlineData(7.3)]
    [InlineData(8.25)]
    [InlineData(4.75)]
    public void ValidateHalfStepScore_Should_Reject_Non_HalfStep_Inputs_Without_Silent_Rounding(decimal invalidHalfStep)
    {
        // DEC-ADR-019 #2 (1B): Explicitly reject non-0.5 inputs instead of silently rounding raw lecturer inputs
        var act = () => GradeCalculator.ValidateHalfStepScore(invalidHalfStep, "Điểm KTTX");

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_NOT_HALF_STEP");
    }

    [Fact]
    public void TryCalculateComponentAverage_Should_Return_Null_When_Required_Component_Missing_Never_Zero()
    {
        GradeCalculator.TryCalculateComponentAverage(8.0m, null, 8.5m, hasPractice: true).Should().BeNull();
        GradeCalculator.TryCalculateComponentAverage(null, 8.0m, 8.5m, hasPractice: true).Should().BeNull();
        GradeCalculator.TryCalculateComponentAverage(8.0m, null, null, hasPractice: false).Should().BeNull();
    }

    [Fact]
    public void TryCalculateComponentAverage_WithoutPractice_When_PracticeScore_Provided_Should_Throw()
    {
        var act = () => GradeCalculator.TryCalculateComponentAverage(
            regularScore: 7.5m,
            practiceScore: 8.0m,
            midtermScore: 7.0m,
            hasPractice: false);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_PRACTICE_NOT_APPLICABLE");
    }

    [Fact]
    public void CalculateComponentAverage_WithPractice_Should_Use_Four_Part_Weighted_Formula()
    {
        // (KTTX=6.0 + TH=6.0 + 2*GHP=13.0) / 4 = 25.0 / 4 = 6.25 -> rounded to 6.5
        var bp = GradeCalculator.CalculateComponentAverage(
            regularScore: 6.0m,
            practiceScore: 6.0m,
            midtermScore: 6.5m,
            hasPractice: true);

        bp.Should().Be(6.5m);
    }

    [Fact]
    public void CalculateComponentAverage_WithPractice_MissingPracticeScore_Should_Throw_And_Not_Default_To_Zero()
    {
        var act = () => GradeCalculator.CalculateComponentAverage(
            regularScore: 8.0m,
            practiceScore: null,
            midtermScore: 8.0m,
            hasPractice: true);

        act.Should().Throw<DomainException>()
            .Where(e => e.ErrorCode == "GRADE_MISSING_PRACTICE");
    }

    [Fact]
    public void CalculateComponentAverage_WithoutPractice_Should_Use_Three_Part_Weighted_Formula()
    {
        // (KTTX=7.0 + 2*GHP=15.0) / 3 = 22 / 3 = 7.3333... -> rounded to 7.5
        var bp = GradeCalculator.CalculateComponentAverage(
            regularScore: 7.0m,
            practiceScore: null,
            midtermScore: 7.5m,
            hasPractice: false);

        bp.Should().Be(7.5m);
    }

    [Fact]
    public void CalculateCourseScore_Should_Use_Already_Rounded_BP_Before_Computing_HP()
    {
        // Proof of FR-GR-010 (Decision 8.55A):
        // Raw BP = 6.25 -> Rounded BP = 6.5.
        // With CP = 7.0:
        // Using rounded BP (6.5): 6.5 * 0.4 + 7.0 * 0.6 = 2.6 + 4.2 = 6.80 -> rounds to 7.0!
        // (Whereas unrounded 6.25 * 0.4 + 7.0 * 0.6 = 6.70 would have rounded to 6.5).
        var roundedBp = GradeCalculator.CalculateComponentAverage(6.0m, 6.0m, 6.5m, hasPractice: true);
        var hp = GradeCalculator.CalculateCourseScore(roundedBp, finalExamScore: 7.0m);

        roundedBp.Should().Be(6.5m);
        hp.Should().Be(7.0m);
    }

    [Theory]
    [InlineData(4.5, 9.0, false)]
    [InlineData(9.0, 4.5, false)]
    [InlineData(5.0, 5.0, true)]
    public void IsCoursePassed_Should_Require_Both_BP_And_CP_At_Least_5(decimal bp, decimal cp, bool expectedPassed)
    {
        // FR-GR-013: Even if weighted HP >= 5.0, failing either BP (<5) or CP (<5) means NOT passed.
        GradeCalculator.IsCoursePassed(bp, cp).Should().Be(expectedPassed);
    }
}
