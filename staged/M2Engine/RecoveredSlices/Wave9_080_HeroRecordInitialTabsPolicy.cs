using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// The ViewHeroRcd DFM starts on its fifth top-level page and preserves three
/// different nested job-page selections. ShowHumData later resets them all to 0.
/// </summary>
public static class Wave9_080_HeroRecordInitialTabsPolicy
{
    public static void Apply(TabControl hero, IReadOnlyList<TabControl> jobPages)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(jobPages);
        if (jobPages.Count != 3)
            throw new ArgumentException("The hero viewer has exactly three job page controls.", nameof(jobPages));

        hero.SelectedIndex = 4; // PageControlHero.ActivePage = TabSheet1 (successive magic)
        jobPages[0].SelectedIndex = 2; // PageControlHeroJob0.ActivePage = TabSheet9
        jobPages[1].SelectedIndex = 0; // PageControlHeroJob1.ActivePage = TabSheet10
        jobPages[2].SelectedIndex = 2; // PageControlHeroJob2.ActivePage = TabSheet15
    }
}
