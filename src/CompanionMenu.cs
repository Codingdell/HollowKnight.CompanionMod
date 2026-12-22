using System;
using System.Collections.Generic;
using Satchel.BetterMenus;

namespace CompanionMod
{
    // The mod menu (Options > Mods > Companion), built with Satchel's BetterMenus. A main page opens seven pages:
    // Companions (who is in the party), Appearance (skins and health bars, see AppearancePage), Combat (damage, health,
    // speed, parry), Charms (what each companion wears), Controls (the keys), Experimental (unfinished features, see
    // ExperimentalPage) and What's new (every version, see WhatsNew).
    // Every menu is made once; its texts are set again each time the menu is opened, so another game language shows up
    // without restarting. The Appearance page is built new each time, so new skin folders and mask pictures show up too.
    // Only this file, AppearancePage and StepSlider use Satchel, so the rest of the mod does not depend on it.
    internal static class CompanionMenu
    {
        private static Menu main, combat, controls, charms;

        // The Charms page shows one companion at a time (picked in its first row).
        private static int charmSlot;
        private static readonly HorizontalOption[] charmOptions = new HorizontalOption[CompanionCharms.Count];

        // Texts that depend on the game's language: each entry sets the name (and description) again.
        private static readonly List<Action> relabel = new List<Action>();

        // Called by the Modding API when the player opens the mod's menu. modList is the screen Back leads to.
        internal static MenuScreen Build(MenuScreen modList)
        {
            if (main == null) CreateMenus();
            Relabel();
            MenuScreen screen = main.GetMenuScreen(modList);
            Loc.WriteTemplate();   // lang/template.txt, for translators
            return screen;
        }

        private static void CreateMenus()
        {
            combat = new Menu("Combat", new Element[]
            {
                // How hard companions hit: 25% to 500% in steps of 25.
                new StepSlider(Loc.T("Companion damage"), v => CompanionModMain.Cfg.DamagePercent = (int)v * 25,
                    () => Clamp(CompanionModMain.Cfg.DamagePercent / 25, 1, 20), 1, 20, 25, "%", "damage"),
                // Enemies take less damage from everyone, so they last longer: 100% to 1000% in steps of 50.
                new StepSlider(Loc.T("Enemy health"), v => CompanionModMain.Cfg.EnemyHealthPercent = (int)v * 50,
                    () => Clamp(CompanionModMain.Cfg.EnemyHealthPercent / 50, 2, 20), 2, 20, 50, "%", "enemyhealth"),
                Option("speed", () => Loc.T("Companion speed"), () => Loc.T("Match your running speed, or use base speed."),
                    () => Loc.Map(CompanionModMain.SpeedChoices),
                    v => CompanionModMain.Cfg.Speed = v, () => CompanionModMain.Cfg.Speed),
                Option("mortal", () => Loc.T("Companion health"), () => Loc.T("Mortal companions can die. They return at a bench."),
                    () => Loc.Map(CompanionModMain.HealthChoices),
                    v => CompanionModMain.Cfg.Mortal = v, () => CompanionModMain.Cfg.Mortal),
                Option("parry", () => Loc.T("Companion parry"), () => Loc.T("How often companions parry attacks. Perfect parries every hit, so they never take enemy hits."),
                    () => Loc.Map(CompanionModMain.ParryChoices),
                    v => CompanionModMain.Cfg.Parry = v, () => CompanionModMain.Cfg.Parry),
                // Seconds for a mortal companion to heal from no masks to all masks (whole seconds, 1 to 60).
                new StepSlider(Loc.T("Full heal time"), v => CompanionModMain.Cfg.HealSeconds = (int)v,
                    () => CompanionModMain.Cfg.HealSeconds, 1, 60, 1, " s", "healseconds")
            });

            // Charms: pick a companion in the first row, then switch its charms on or off.
            var charmRows = new List<Element>();
            charmRows.Add(Option("charmslot", () => Loc.T("Companion"), () => Loc.T("Whose charms are shown below."),
                () => CharmSlotNames(),
                v =>
                {
                    charmSlot = v;
                    foreach (HorizontalOption o in charmOptions) o.Update();   // show the charms of that companion
                },
                () => charmSlot));
            for (int i = 0; i < CompanionCharms.Count; i++)
            {
                int charm = i;
                charmOptions[charm] = Option("charm" + charm, () => Loc.T(CompanionCharms.Names[charm]),
                    () => Loc.T(CompanionCharms.Descriptions[charm]) + " " + Loc.T("Works while you own the charm."),
                    () => Loc.Map(CompanionModMain.ExtraChoices),
                    v => CompanionCharms.Choose(charmSlot, charm, v == 1),
                    () => CompanionCharms.Chosen(charmSlot, charm) ? 1 : 0);
                charmRows.Add(charmOptions[charm]);
            }
            charms = new Menu("Charms", charmRows.ToArray());

            // Controls: the keyboard key and the controller button of each action.
            controls = new Menu("Controls", new Element[]
            {
                Blueprints.KeyAndButtonBind(Loc.T("Teleport companions"), CompanionModMain.Cfg.Keys.TeleportKey,
                    CompanionModMain.Cfg.Keys.TeleportButton, "teleport")
            });

            main = new Menu("Companion", new Element[]
            {
                Page("page-companions", () => Loc.T("Companions"), () => Loc.T("Who is in the party."),
                    () => BuildCompanions().GetMenuScreen(main.menuScreen)),
                Page("page-appearance", () => Loc.T("Appearance"), () => Loc.T("Skins and health bars."),
                    () => AppearancePage.Build().GetMenuScreen(main.menuScreen)),
                Page("page-combat", () => Loc.T("Combat"), () => Loc.T("Damage, health, speed and parry."),
                    () => combat.GetMenuScreen(main.menuScreen)),
                Page("page-charms", () => Loc.T("Charms"), () => Loc.T("Charms for each companion."),
                    () =>
                    {
                        charmSlot = 0;
                        return charms.GetMenuScreen(main.menuScreen);
                    }),
                Page("page-controls", () => Loc.T("Controls"), () => Loc.T("Keys and buttons."),
                    () => controls.GetMenuScreen(main.menuScreen)),
                Page("page-experimental", () => Loc.T("Experimental"), () => Loc.T("Unfinished features. They may break or change."),
                    () => ExperimentalPage.Build().GetMenuScreen(main.menuScreen)),
                Page("page-whatsnew", () => Loc.T("What's new"), () => Loc.T("Every version of the mod, and which ones are published."),
                    () => WhatsNew.BuildList().GetMenuScreen(main.menuScreen))
            });
        }

        // Companions: who joins the party. Four slots, each a Knight clone, Hornet or nobody, plus one extra Hornet.
        // Regret is not here: he has a place of his own on the Experimental page.
        // Built each time the page is opened.
        private static Menu BuildCompanions()
        {
            var party = new List<Element>();
            for (int i = 0; i < CompanionModMain.MaxSlots; i++)
            {
                int slot = i;
                party.Add(new HorizontalOption(Loc.F("Companion {0}", slot + 1), Loc.T("Knight clone, Hornet, or nobody."),
                    Loc.Map(CompanionModMain.SlotChoices), v => CompanionModMain.SetSlotType(slot, v), () => CompanionModMain.SlotType(slot), "slot" + slot));
            }
            party.Add(new HorizontalOption(Loc.T("Extra Hornet"), Loc.T("Hornet joins as a fifth companion."),
                Loc.Map(CompanionModMain.ExtraChoices),
                v => CompanionModMain.Cfg.ExtraHornet = v, () => CompanionModMain.Cfg.ExtraHornet, "extrahornet"));
            return new Menu(Loc.T("Companions"), party.ToArray());
        }


        // A row that cycles through a list. The texts and the list are asked again on every Relabel.
        private static HorizontalOption Option(string id, Func<string> name, Func<string> description, Func<string[]> values,
            Action<int> save, Func<int> load)
        {
            var option = new HorizontalOption(name(), description(), values(), save, load, id);
            relabel.Add(() =>
            {
                option.Name = name();
                option.Description = description();
                option.Values = values();
            });
            return option;
        }

        // A button that opens another page.
        private static MenuButton Page(string id, Func<string> name, Func<string> description, Func<MenuScreen> screen)
        {
            var button = new MenuButton(name(), description(), _ => Satchel.BetterMenus.Utils.GoToMenuScreen(screen()), true, id);
            relabel.Add(() =>
            {
                button.Name = name();
                button.Description = description();
            });
            return button;
        }

        // "Companion 1" to "Companion 4" and "Extra Hornet", for the first row of the Charms page.
        private static string[] CharmSlotNames()
        {
            // Regret (the last slot) is left out: he is experimental and has no charms or health bar choice.
            string[] names = new string[CompanionModMain.TotalSlots - 1];
            for (int i = 0; i < CompanionModMain.MaxSlots; i++) names[i] = Loc.F("Companion {0}", i + 1);
            names[4] = Loc.T("Extra Hornet");
            return names;
        }

        // Menu text in the game's current language.
        private static void Relabel()
        {
            Loc.Reload();
            foreach (Action a in relabel) a();
            combat.Find("damage").Name = Loc.T("Companion damage");
            combat.Find("enemyhealth").Name = Loc.T("Enemy health");
            combat.Find("healseconds").Name = Loc.T("Full heal time");
            main.Name = Loc.T("Companion");
            combat.Name = Loc.T("Combat");
            controls.Name = Loc.T("Controls");
            charms.Name = Loc.T("Charms");
        }

        private static int Clamp(int value, int min, int max)
        {
            return value < min ? min : (value > max ? max : value);
        }
    }
}
