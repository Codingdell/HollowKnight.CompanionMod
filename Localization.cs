using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace CompanionMod
{
    // Menu text in the language the game is set to. The English text of a string is also its key, so a string that
    // has no translation simply stays English.
    //
    // Simplified Chinese, Russian, Brazilian Portuguese and Japanese are built in. Any other language can be added without touching the code: copy
    // Mods/CompanionMod/lang/template.txt (written whenever the menu is opened) to a file named after the game's
    // language code, for example fr.txt, de.txt or ja.txt, and change the text after each " = ". A file in the lang
    // folder also overrides a built-in translation of the same language.
    internal static class Loc
    {
        private static string code = "en";
        private static Dictionary<string, string> table = new Dictionary<string, string>();
        private static readonly List<string> seen = new List<string>();

        private static string LangDir
        {
            get { return Path.Combine(Application.dataPath, "Managed/Mods/CompanionMod/lang"); }
        }

        // Picks the table for the game's current language. Called each time the menu is built.
        internal static void Reload()
        {
            code = CurrentCode();
            table = new Dictionary<string, string>();

            Dictionary<string, string> builtIn = BuiltIn(code);
            if (builtIn != null) Add(builtIn);

            try
            {
                string file = Path.Combine(LangDir, code + ".txt");
                if (File.Exists(file))
                {
                    var fromFile = new Dictionary<string, string>();
                    foreach (string raw in File.ReadAllLines(file, Encoding.UTF8))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line[0] == '#') continue;
                        int cut = line.IndexOf(" = ", StringComparison.Ordinal);
                        if (cut <= 0) continue;
                        string value = line.Substring(cut + 3).Trim();
                        if (value.Length > 0) fromFile[line.Substring(0, cut).Trim()] = value;
                    }
                    Add(fromFile);
                }
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Language file for '" + code + "' could not be read: " + e.Message);
            }
        }

        private static void Add(Dictionary<string, string> more)
        {
            foreach (KeyValuePair<string, string> kv in more) table[kv.Key] = kv.Value;
        }

        // The game's language as a lower case code ("en", "zh", "fr"...). Read by name so a different game version
        // cannot break the build; "en" if it cannot be found.
        private static string CurrentCode()
        {
            try
            {
                Type language = typeof(GameManager).Assembly.GetType("Language.Language");
                MethodInfo current = language != null ? language.GetMethod("CurrentLanguage", BindingFlags.Public | BindingFlags.Static) : null;
                if (current != null)
                {
                    object value = current.Invoke(null, null);
                    if (value != null) return value.ToString().ToLowerInvariant();
                }
            }
            catch (Exception)
            {
            }
            return "en";
        }

        internal static string T(string english)
        {
            if (!seen.Contains(english)) seen.Add(english);
            string translated;
            return table.TryGetValue(english, out translated) ? translated : english;
        }

        internal static string F(string english, params object[] args)
        {
            return string.Format(T(english), args);
        }

        internal static string[] Map(string[] english)
        {
            string[] result = new string[english.Length];
            for (int i = 0; i < english.Length; i++) result[i] = T(english[i]);
            return result;
        }

        // A starting point for a translator: every string the menu has used, each as "English = English".
        internal static void WriteTemplate()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# CompanionMod menu text. Copy this file to <language code>.txt (for example fr.txt, de.txt, ja.txt),");
                sb.AppendLine("# then change the text AFTER each \" = \". Leave the English text before it as it is.");
                sb.AppendLine("# {0} stands for a number and must stay. Lines that start with # are ignored. Save as UTF-8.");
                foreach (string s in seen) sb.AppendLine(s + " = " + s);

                Directory.CreateDirectory(LangDir);
                string file = Path.Combine(LangDir, "template.txt");
                string text = sb.ToString();
                if (!File.Exists(file) || File.ReadAllText(file, Encoding.UTF8) != text)
                    File.WriteAllText(file, text, new UTF8Encoding(false));
            }
            catch (Exception e)
            {
                CompanionModMain.Say("Language template could not be written: " + e.Message);
            }
        }

        // The built-in translation for a language code, or null.
        private static Dictionary<string, string> BuiltIn(string code)
        {
            if (code.StartsWith("zh")) return Chinese();
            if (code.StartsWith("ru")) return Russian();
            if (code.StartsWith("pt")) return Portuguese();
            if (code.StartsWith("ja")) return Japanese();
            return null;
        }

        // Russian.
        private static Dictionary<string, string> Russian()
        {
            return new Dictionary<string, string>
            {
                { "Companion damage", "Урон спутников" },
                { "How hard companions hit.", "Сила ударов спутников." },
                { "Enemy health", "Здоровье врагов" },
                { "Enemies take less damage, so they last longer.", "Враги получают меньше урона и держатся дольше." },
                { "Companion speed", "Скорость спутников" },
                { "Match your running speed, or use base speed.", "Как ваш бег или базовая скорость." },
                { "Companion health", "Здоровье спутников" },
                { "Mortal companions can die. They return at a bench.", "Смертные спутники могут умереть. Возрождаются у скамьи." },
                { "Companion parry", "Парирование спутников" },
                { "How often companions parry attacks.", "Как часто спутники парируют атаки." },
                { "Companion {0}", "Спутник {0}" },
                { "Knight clone, Hornet, or nobody.", "Клон Рыцаря, Хорнет или никого." },
                { "Companion {0} skin", "Скин спутника {0}" },
                { "Custom Knight skin. Hornet has no skins.", "Скин Custom Knight. У Хорнет скинов нет." },
                { "Extra Hornet", "Доп. Хорнет" },
                { "Hornet joins as a fifth companion.", "Хорнет присоединяется как пятый спутник." },
                { "As player", "Как у игрока" },
                { "Companion {0} healthbar", "Шкала здоровья спутника {0}" },
                { "Extra Hornet healthbar", "Шкала здоровья доп. Хорнет" },
                { "Mask style. Your own PNGs in the masks folder are listed too.", "Стиль масок. Ваши PNG из папки masks тоже в списке." },
                { "Default", "Обычная" },
                { "Deer", "Олень" },
                { "Moose", "Лось" },
                { "Beetle", "Жук" },
                { "Rhino", "Носорог" },
                { "Wasp", "Оса" },
                { "Match player", "Как игрок" },
                { "Base speed", "Базовая" },
                { "Immortal", "Бессмертные" },
                { "Mortal", "Смертные" },
                { "Off", "Выкл" },
                { "On", "Вкл" },
                { "Rare", "Редко" },
                { "Normal", "Обычно" },
                { "Often", "Часто" },
                { "Knight clone", "Клон Рыцаря" },
                { "Hornet", "Хорнет" }
            };
        }

        // Portuguese (Brazil).
        private static Dictionary<string, string> Portuguese()
        {
            return new Dictionary<string, string>
            {
                { "Companion damage", "Dano dos companheiros" },
                { "How hard companions hit.", "Força dos golpes dos companheiros." },
                { "Enemy health", "Vida dos inimigos" },
                { "Enemies take less damage, so they last longer.", "Os inimigos sofrem menos dano e duram mais." },
                { "Companion speed", "Velocidade dos companheiros" },
                { "Match your running speed, or use base speed.", "Igual à sua corrida, ou velocidade base." },
                { "Companion health", "Vida dos companheiros" },
                { "Mortal companions can die. They return at a bench.", "Companheiros mortais podem morrer. Voltam em um banco." },
                { "Companion parry", "Aparar dos companheiros" },
                { "How often companions parry attacks.", "Com que frequência os companheiros aparam ataques." },
                { "Companion {0}", "Companheiro {0}" },
                { "Knight clone, Hornet, or nobody.", "Clone do Cavaleiro, Hornet ou ninguém." },
                { "Companion {0} skin", "Skin do companheiro {0}" },
                { "Custom Knight skin. Hornet has no skins.", "Skin do Custom Knight. Hornet não tem skins." },
                { "Extra Hornet", "Hornet extra" },
                { "Hornet joins as a fifth companion.", "Hornet se junta como quinto companheiro." },
                { "As player", "Como o jogador" },
                { "Companion {0} healthbar", "Barra de vida do companheiro {0}" },
                { "Extra Hornet healthbar", "Barra de vida da Hornet extra" },
                { "Mask style. Your own PNGs in the masks folder are listed too.", "Estilo da máscara. Seus PNGs da pasta masks também aparecem." },
                { "Default", "Padrão" },
                { "Deer", "Cervo" },
                { "Moose", "Alce" },
                { "Beetle", "Besouro" },
                { "Rhino", "Rinoceronte" },
                { "Wasp", "Vespa" },
                { "Match player", "Igual ao jogador" },
                { "Base speed", "Velocidade base" },
                { "Immortal", "Imortais" },
                { "Mortal", "Mortais" },
                { "Off", "Desl." },
                { "On", "Lig." },
                { "Rare", "Raro" },
                { "Normal", "Normal" },
                { "Often", "Frequente" },
                { "Knight clone", "Clone do Cavaleiro" },
                { "Hornet", "Hornet" }
            };
        }

        // Japanese.
        private static Dictionary<string, string> Japanese()
        {
            return new Dictionary<string, string>
            {
                { "Companion damage", "仲間のダメージ" },
                { "How hard companions hit.", "仲間の攻撃の強さ。" },
                { "Enemy health", "敵の体力" },
                { "Enemies take less damage, so they last longer.", "敵が受けるダメージが減り、長持ちします。" },
                { "Companion speed", "仲間の速度" },
                { "Match your running speed, or use base speed.", "あなたの走る速さに合わせるか、基本速度を使います。" },
                { "Companion health", "仲間の体力" },
                { "Mortal companions can die. They return at a bench.", "死亡する仲間は倒れ、ベンチで休むと復活します。" },
                { "Companion parry", "仲間のパリィ" },
                { "How often companions parry attacks.", "仲間が攻撃をパリィする頻度。" },
                { "Companion {0}", "仲間{0}" },
                { "Knight clone, Hornet, or nobody.", "ナイトのクローン、ホーネット、またはなし。" },
                { "Companion {0} skin", "仲間{0}のスキン" },
                { "Custom Knight skin. Hornet has no skins.", "Custom Knight のスキン。ホーネットにスキンはありません。" },
                { "Extra Hornet", "追加ホーネット" },
                { "Hornet joins as a fifth companion.", "ホーネットが5人目の仲間として加わります。" },
                { "As player", "プレイヤーと同じ" },
                { "Companion {0} healthbar", "仲間{0}の体力バー" },
                { "Extra Hornet healthbar", "追加ホーネットの体力バー" },
                { "Mask style. Your own PNGs in the masks folder are listed too.", "マスクの見た目。masks フォルダの PNG も選べます。" },
                { "Default", "標準" },
                { "Deer", "シカ" },
                { "Moose", "ヘラジカ" },
                { "Beetle", "カブトムシ" },
                { "Rhino", "サイ" },
                { "Wasp", "ハチ" },
                { "Match player", "プレイヤーに合わせる" },
                { "Base speed", "基本速度" },
                { "Immortal", "不死" },
                { "Mortal", "死亡あり" },
                { "Off", "オフ" },
                { "On", "オン" },
                { "Rare", "少なめ" },
                { "Normal", "普通" },
                { "Often", "多め" },
                { "Knight clone", "ナイトのクローン" },
                { "Hornet", "ホーネット" }
            };
        }

        // Simplified Chinese.
        private static Dictionary<string, string> Chinese()
        {
            return new Dictionary<string, string>
            {
                { "Companion damage", "同伴伤害" },
                { "How hard companions hit.", "同伴的攻击力度。" },
                { "Enemy health", "敌人生命" },
                { "Enemies take less damage, so they last longer.", "敌人受到的伤害更低，战斗更持久。" },
                { "Companion speed", "同伴速度" },
                { "Match your running speed, or use base speed.", "与你的奔跑速度一致，或使用基础速度。" },
                { "Companion health", "同伴生命" },
                { "Mortal companions can die. They return at a bench.", "有生命的同伴会死亡，在长椅休息后复活。" },
                { "Companion parry", "同伴格挡" },
                { "How often companions parry attacks.", "同伴格挡攻击的频率。" },
                { "Companion {0}", "同伴{0}" },
                { "Knight clone, Hornet, or nobody.", "骑士分身、大黄蜂，或无。" },
                { "Companion {0} skin", "同伴{0}外观" },
                { "Custom Knight skin. Hornet has no skins.", "Custom Knight 外观。大黄蜂没有外观。" },
                { "Extra Hornet", "额外大黄蜂" },
                { "Hornet joins as a fifth companion.", "大黄蜂作为第五名同伴加入。" },
                { "As player", "同玩家" },
                { "Companion {0} healthbar", "同伴{0}生命条" },
                { "Extra Hornet healthbar", "额外大黄蜂生命条" },
                { "Mask style. Your own PNGs in the masks folder are listed too.", "面具样式。masks 文件夹里的 PNG 也会列出。" },
                { "Default", "默认" },
                { "Deer", "鹿" },
                { "Moose", "驼鹿" },
                { "Beetle", "甲虫" },
                { "Rhino", "犀牛" },
                { "Wasp", "黄蜂" },
                { "Match player", "与玩家一致" },
                { "Base speed", "基础速度" },
                { "Immortal", "不死" },
                { "Mortal", "会死亡" },
                { "Off", "关" },
                { "On", "开" },
                { "Rare", "少" },
                { "Normal", "正常" },
                { "Often", "频繁" },
                { "Knight clone", "骑士分身" },
                { "Hornet", "大黄蜂" }
            };
        }
    }
}
