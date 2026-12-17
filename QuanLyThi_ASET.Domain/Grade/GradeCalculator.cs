using QuanLyThi_ASET.Domain.Common;

namespace QuanLyThi_ASET.Domain.Grade;

/// <summary>
/// Pure domain grade rounding & formula rules confirmed in SRS FR-GR-007..013 and ADR-012.
/// - Scale: 0.0 to 10.0
/// - Rounding increment: 0.5
///   * .00 to .24 -> .0
///   * .25 to .74 -> .5
///   * .75 to .99 -> next integer (.0)
/// - BP is rounded to 0.5 BEFORE calculating HP.
/// - Pass condition: both rounded BP >= 5.0 and CP >= 5.0.
/// </summary>
public static class GradeCalculator
{
    public const decimal MinScore = 0.0m;
    public const decimal MaxScore = 10.0m;
    public const decimal PassThreshold = 5.0m;
    public const decimal DefaultComponentWeight = 0.4m;
    public const decimal DefaultFinalExamWeight = 0.6m;

    public static decimal ValidateRange(decimal score, string componentName = "Điểm")
    {
        Guard.Ensure(
            score >= MinScore && score <= MaxScore,
            "GRADE_OUT_OF_RANGE",
            $"{componentName} phải nằm trong thang điểm từ {MinScore:0.#} đến {MaxScore:0.#}.");

        return score;
    }

    /// <summary>
    /// Rounds a raw score on [0, 10] to the nearest 0.5 step according to FR-GR-009:
    /// [x.00, x.25) -> x.0; [x.25, x.75) -> x.5; [x.75, x+1.00) -> x+1.0.
    /// </summary>
    public static decimal RoundToHalfStep(decimal rawScore)
    {
        ValidateRange(rawScore);
        var rounded = Math.Round(rawScore * 2m, 0, MidpointRounding.AwayFromZero) / 2m;
        return Math.Clamp(rounded, MinScore, MaxScore);
    }

    /// <summary>
    /// Calculates rounded BP (Điểm bộ phận) per FR-GR-007 & FR-GR-010.
    /// Missing required scores must never default to 0 (08_OPEN_DECISIONS.md).
    /// </summary>
    public static decimal CalculateComponentAverage(decimal regularScore, decimal? practiceScore, decimal midtermScore, bool hasPractice)
    {
        ValidateRange(regularScore, "Điểm KTTX");
        ValidateRange(midtermScore, "Điểm GHP");

        decimal rawAverage;
        if (hasPractice)
        {
            Guard.Ensure(
                practiceScore.HasValue,
                "GRADE_MISSING_PRACTICE",
                "Học phần có thực hành bắt buộc phải có điểm Thực hành (TH) trước khi tính điểm bộ phận (BP).");

            ValidateRange(practiceScore!.Value, "Điểm TH");
            rawAverage = (regularScore + practiceScore.Value + (2m * midtermScore)) / 4m;
        }
        else
        {
            rawAverage = (regularScore + (2m * midtermScore)) / 3m;
        }

        return RoundToHalfStep(rawAverage);
    }

    /// <summary>
    /// Calculates rounded HP (Điểm học phần) from ALREADY ROUNDED BP and CP per FR-GR-008 & FR-GR-010.
    /// </summary>
    public static decimal CalculateCourseScore(decimal roundedComponentScore, decimal finalExamScore)
    {
        ValidateRange(roundedComponentScore, "Điểm BP");
        ValidateRange(finalExamScore, "Điểm CP");

        var bpRounded = RoundToHalfStep(roundedComponentScore);
        var rawCourseScore = (bpRounded * DefaultComponentWeight) + (finalExamScore * DefaultFinalExamWeight);
        return RoundToHalfStep(rawCourseScore);
    }

    public static bool IsEligibleForFinalExam(decimal roundedComponentScore)
        => ValidateRange(roundedComponentScore, "Điểm BP") >= PassThreshold;

    public static bool IsCoursePassed(decimal roundedComponentScore, decimal finalExamScore)
        => ValidateRange(roundedComponentScore, "Điểm BP") >= PassThreshold
           && ValidateRange(finalExamScore, "Điểm CP") >= PassThreshold;
}
