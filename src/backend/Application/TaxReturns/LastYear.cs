namespace KryptoSteuer.Application.TaxReturns;

/// <summary>
/// Übernimmt aus dem Vorjahr, was von Jahr zu Jahr gleich bleibt: Kinder, Art der Einnahmen, Arbeitsweg, Behinderung. Beträge und Tage nie, sie gelten nur für ihr Jahr.
/// Jede übernommene Angabe ist als solche vorgemerkt, bis der Nutzer sie bestätigt.
/// </summary>
public static class LastYear
{
    public static ReturnInputs Carry(ReturnInputs last, int year)
    {
        var children = (last.Children ?? []).Where(c => c.BirthDate is { } born && born.AddYears(25) > new DateOnly(year, 1, 1))
            .Select(c => new ReturnChild { Name = c.Name, BirthDate = c.BirthDate, TaxId = c.TaxId, OtherParent = c.OtherParent, DisabilityGrade = c.DisabilityGrade, DisabilityMark = c.DisabilityMark }).ToList();
        var answers = new Dictionary<string, string>();
        void Mark(string question, bool given)
        {
            if (given) answers[question] = Answer.Carried;
        }

        Mark("income", last.OtherIncomeKinds is { Count: > 0 });
        Mark("children", children.Count > 0);
        Mark("singleparent", last.SingleParent == true);
        Mark("commute", last.CommuteKilometres is not null);
        Mark("pension", last.PensionStartYear is not null);
        Mark("disability", last.DisabilityGrade is not null || last.DisabilityMark is not null);
        return new ReturnInputs
        {
            OtherIncomeKinds = last.OtherIncomeKinds, Children = children.Count > 0 ? children : null, SingleParent = last.SingleParent == true ? true : null,
            CommuteKilometres = last.CommuteKilometres, CommuteByCar = last.CommuteByCar, PensionStartYear = last.PensionStartYear,
            DisabilityGrade = last.DisabilityGrade, DisabilityMark = last.DisabilityMark, Answers = answers.Count > 0 ? answers : null,
        };
    }
}
