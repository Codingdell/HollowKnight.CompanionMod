using System;
using System.Collections.Generic;
using Satchel.BetterMenus;

namespace CompanionMod
{
    // The "What's new" pages: the list of every version of the mod from the first one to this one, with its status and a
    // short summary. Pressing a version opens its page. To add a version, add an entry at the top of Entries.
    //
    // Statuses: Published = released on GitHub and Lumafly. Private = tested by the author only, never released on its own
    // (what it brought is in the next published version).
    internal static class WhatsNew
    {
        private enum Status { Published, Private }

        private sealed class Entry
        {
            internal string Version;
            internal Status State;
            internal bool ThisVersion;
            internal string Title;
            internal string[] Lines;
        }

        // The newest first. Keep every line short: one line is one row in the menu.
        private static readonly Entry[] Entries =
        {
            new Entry
            {
                Version = "1.4.0", State = Status.Published, ThisVersion = true, Title = "Menu pages, charms, Experimental",
                Lines = new[]
                {
                    "A new menu in pages (needs the Satchel mod)",
                    "Charms for each companion",
                    "Teleport key (T) brings your companions to you",
                    "Perfect parry, sliders and a full heal time setting",
                    "Skins and health bars in two columns, with pictures",
                    "The default health bar mask is the Hollow Knight mask",
                    "New Experimental page with Regret, a saber duelist",
                    "New What's new page (this one)",
                    "Includes every fix of 1.3.1"
                }
            },
            new Entry
            {
                Version = "1.3.1", State = Status.Private, Title = "Hotfix",
                Lines = new[]
                {
                    "Never released on its own. Its fixes are in 1.4.0.",
                    "Fixed companions falling at the start of a new game",
                    "Skin files are found whatever their capital letters",
                    "Companions are put down where there is ground"
                }
            },
            new Entry
            {
                Version = "1.3.0", State = Status.Published, Title = "Radiance, languages, health bars",
                Lines = new[]
                {
                    "Radiance fight: wider detection, dodging, void safety",
                    "Menu in English, Chinese, Russian, Portuguese, Japanese",
                    "Heal and double jump particles",
                    "Extra Hornet as a fifth companion",
                    "Health bar mask for each companion, your own pictures too",
                    "Fixed Hornet floating above the floor"
                }
            },
            new Entry
            {
                Version = "1.2.0", State = Status.Published, Title = "Hornet and mortal companions",
                Lines = new[]
                {
                    "Hornet as a companion, with her own moves",
                    "Mortal companions: masks, dodging, healing, dying",
                    "Companions parry and answer with a riposte",
                    "Retreat to heal, spell skins, Hornet's barb",
                    "Includes everything from 1.1.0"
                }
            },
            new Entry
            {
                Version = "1.1.0", State = Status.Private, Title = "Party update",
                Lines = new[]
                {
                    "Never released on its own. It is part of 1.2.0.",
                    "A party of up to four companions, each with a skin",
                    "Companions follow the player's footsteps",
                    "Better boss detection and route finding"
                }
            },
            new Entry
            {
                Version = "1.0.0", State = Status.Published, Title = "First complete release",
                Lines = new[]
                {
                    "A companion clone with the Knight's own animations",
                    "Nail slashes, pogo, dash, wall jump, nail arts, spells",
                    "Fights bosses and finds its way to you",
                    "Speed matching and Custom Knight skins"
                }
            }
        };

        // The list page: one button per version. Built each time it is opened.
        internal static Menu BuildList()
        {
            Menu list = null;
            var rows = new List<Element>();
            for (int i = 0; i < Entries.Length; i++)
            {
                Entry entry = Entries[i];
                string name = entry.Version + "    " + StatusText(entry);
                rows.Add(new MenuButton(name, Loc.T(entry.Title),
                    _ => Satchel.BetterMenus.Utils.GoToMenuScreen(BuildDetail(entry).GetMenuScreen(list.menuScreen)), true, "ver" + i));
            }
            list = new Menu(Loc.T("What's new"), rows.ToArray());
            return list;
        }

        private static Menu BuildDetail(Entry entry)
        {
            var rows = new List<Element>();
            rows.Add(new TextPanel(StatusText(entry), 1700f, 36, "status"));
            rows.Add(new TextPanel(Loc.T(entry.Title), 1700f, 32, "title"));
            for (int i = 0; i < entry.Lines.Length; i++)
                rows.Add(new TextPanel("- " + Loc.T(entry.Lines[i]), 1700f, 28, "line" + i));
            return new Menu(Loc.F("Version {0}", entry.Version), rows.ToArray());
        }

        private static string StatusText(Entry entry)
        {
            string text = entry.State == Status.Published ? Loc.T("Published") : Loc.T("Private test (author only)");
            return entry.ThisVersion ? text + " - " + Loc.T("this version") : text;
        }
    }
}
