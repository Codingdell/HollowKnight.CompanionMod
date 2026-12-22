using System.Collections.Generic;
using Satchel.BetterMenus;

namespace CompanionMod
{
    // The Experimental page: unfinished things live here instead of in the normal pages. For now that is Regret, who has a
    // place of his own (the Companions page has no Regret and this page has nothing but him). Built each time it is
    // opened, so it always shows the current choice.
    internal static class ExperimentalPage
    {
        internal static Menu Build()
        {
            var rows = new List<Element>();
            rows.Add(new TextPanel(Loc.T("EXPERIMENTAL"), 1700f, 42, "xp-title"));
            rows.Add(new TextPanel(Loc.T("Everything on this page is unfinished."), 1700f, 28, "xp-1"));
            rows.Add(new TextPanel(Loc.T("It may be redone, changed or removed in a later update."), 1700f, 28, "xp-2"));
            rows.Add(new TextPanel(Loc.T("It can break, and many things may not work yet."), 1700f, 28, "xp-3"));
            rows.Add(new HorizontalOption(Loc.T("Regret"),
                Loc.T("A saber duelist with his own moves, in a place of his own on top of the other companions. Experimental."),
                Loc.Map(CompanionModMain.ExtraChoices),
                v => CompanionModMain.Cfg.ExtraRegret = v,
                () => CompanionModMain.Cfg.ExtraRegret, "regret"));
            return new Menu(Loc.T("Experimental"), rows.ToArray());
        }
    }
}
