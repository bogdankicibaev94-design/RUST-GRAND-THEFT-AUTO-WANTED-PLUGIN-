using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Newtonsoft.Json.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Oxide.Core;
using Oxide.Core.Libraries;
using Oxide.Game.Rust.Cui;
using UnityEngine;
using UnityEngine.UI;

namespace Oxide.Plugins
{
    [Info("BerriesSkills", "HyperX", "7.1.0-beta6")]
    public class BerriesSkills : RustPlugin
    {
        private const ulong OwnerUserId = 76561199705997204UL;
        private const string SkillUI = "Berries_Skills_UI";
        private const int SkillTabCount = 7;
        private const int NodesPerTab = 20;
        private const float CardWidth = 0.46f;
        private const float CardHeight = 126f;
        private const float CardGap = 12f;
        private const int SkillTreeDataVersion = 3;

        private Dictionary<ulong, PlayerData> _data = new Dictionary<ulong, PlayerData>();
        private readonly Dictionary<ulong, int> _tab = new Dictionary<ulong, int>();
        private readonly Dictionary<ulong, float> _mountXpCooldown = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, Vector3> _vehicleTravelPositions = new Dictionary<ulong, Vector3>();
        private readonly Dictionary<ulong, float> _vehicleTravelXpCooldown = new Dictionary<ulong, float>();
        private readonly HashSet<ulong> _openUi = new HashSet<ulong>();
        private readonly Dictionary<string, string> _workshopPreviewUrls = new Dictionary<string, string>();
        private readonly List<SkillNode> _tree = BuildSkillTree();

        private class PlayerData
        {
            public int Level = 1;
            public int Points = 15;
            public int TreeVersion = 0;
            public float Xp = 0f;
            public Dictionary<string, int> Skills = new Dictionary<string, int>();
        }

        private class SkillNode
        {
            public string Id;
            public string ParentId;
            public string Title;
            public string Desc;
            public string ItemIcon;
            public string WorkshopId;
            public int Tab;
            public int Max;
            public int Column;
            public int Row;
            public int Branch;
            public int RequiredSpentPoints;
            public float X;
            public float Y;

            public SkillNode(string id, string parentId, int tab, int column, int row,
                int max, string icon, string title, string desc)
            {
                Id = id; ParentId = parentId; Tab = tab; Column = column; Row = row;
                Max = max; ItemIcon = icon; Title = title; Desc = desc;
                WorkshopId = GetWorkshopIdForIcon(icon);
                X = 0.02f + column * 0.14f;
                Y = 0.665f - row * 0.132f;
            }
        }

        // Each lane contains four connected nodes. Existing skill IDs are retained
        // so all previously saved player progress survives this tree expansion.
        private static void AddSkillLane(List<SkillNode> tree, int tab, int column, string[] entries)
        {
            string parent = "";
            for (int row = 0; row < entries.Length; row++)
            {
                string[] parts = entries[row].Split(new[] { '|' }, 4);
                if (parts.Length != 4) continue;

                tree.Add(new SkillNode(
                    parts[0], parent, tab, column, row, 3,
                    parts[1], parts[2], parts[3]
                ));
                parent = parts[0];
            }
        }

        private static readonly string[][] SkillTitles = new string[][]
        {
            new string[] { "ЛЕСОРУБ", "РУДОКОП", "СЕРНЫЙ МАСТЕР", "СБОРЩИК РЕСУРСОВ", "ТОЧНЫЙ СРУБ", "РУДНАЯ ЖИЛА", "МЕТАЛЛУРГИЧЕСКАЯ НАХОДКА", "ГЕОЛОГ HQM", "ПРЯМОЙ СПЛАВ", "КРЕПКИЙ СПЛАВ", "СЕРНЫЙ ЗАПАС", "ВЗРЫВЧАТЫЙ СЛЕД", "СЕРНЫЙ УРОЖАЙ", "ДРЕВЕСНЫЙ ЗАПАС", "УГОЛЬЩИК", "РУДНЫЙ ЭКСПЕРТ", "РАЗВЕДЧИК HQM", "МАГНИТ СКРАПА", "МАГНИТ КОМПОНЕНТОВ", "ПОЛЕВОЙ СБОРЩИК" },
            new string[] { "ОХОТНИК ПО NPC", "ТОЧНЫЙ СНАЙПЕР", "ПОДРЫВНИК", "ЖНЕЦ", "ДРОБОВОЙ ШТУРМ", "ОХОТНИК НА УЧЁНЫХ", "КРИТИЧЕСКИЙ ПРИЦЕЛ", "УБИЙЦА ЭЛИТЫ", "АНТИТАНК", "ОРЛИНЫЙ ГЛАЗ", "СМЕРТЕЛЬНЫЙ ВЫСТРЕЛ", "ГРАНАТОМЁТЧИК", "РАКЕТЧИК", "МАСТЕР ВЗРЫВА", "КРОВОПИЙЦА", "ПАЛАЧ", "БОЕВОЙ МЕДИК", "ШТУРМОВИК-ПП", "СВИНЦОВЫЙ ШТОРМ", "МАСТЕР АВТОМАТОВ" },
            new string[] { "БРОНЕКОЖА", "ТИТАН", "АНТИРАД", "РЕГЕНЕРАТОР ЗАЩИТЫ", "ПОЛЕВОЙ МЕДИК", "БАЛЛИСТИЧЕСКИЙ ЩИТ", "РАДИОФИЛЬТР", "ЗАЩИТНИК", "КРЕПОСТЬ", "КОНТРОЛЬ ДОЗЫ", "РАДИАЦИОННЫЙ ИММУНИТЕТ", "ЗАЖИВИТЕЛЬ", "ЗАПАС КАЛОРИЙ", "ВОДНЫЙ БАЛАНС", "ХИРУРГИЧЕСКАЯ ПОДДЕРЖКА", "ТРАВМАТОЛОГ", "ГЛАВВРАЧ", "КОНТРЗАЩИТА", "ОТВЕТНЫЙ УДАР", "НЕПРОБИВАЕМЫЙ" },
            new string[] { "МАРОДЁР", "РАЗБОРЩИК КОМПОНЕНТОВ", "ЭКОНОМНЫЙ СТРЕЛОК", "УДАЧЛИВЫЙ", "ОХОТНИК ЗА СКРАПОМ", "ПОИСК КОМПОНЕНТОВ", "БЕРЕЖЛИВЫЙ СТРЕЛОК", "ЖАДНОСТЬ", "КРУПНАЯ НАХОДКА", "ТЕХНИК-УТИЛИЗАТОР", "МАСТЕР КОМПОНЕНТОВ", "ТОЧНЫЙ РАСХОД", "АРСЕНАЛЬЩИК", "ПОЛЕЗНЫЙ ХЛАМ", "БЫСТРЫЙ ПОИСК", "ОПЫТНЫЙ МАРОДЁР", "МАСТЕР ДОБЫЧИ", "СЧАСТЛИВАЯ МОНЕТА", "ЗОЛОТАЯ УДАЧА", "ЛЕГЕНДА УДАЧИ" },
            new string[] { "ПЕРВАЯ ПОМОЩЬ", "РЕГЕНЕРАЦИЯ", "ОЧИСТКА КРОВИ", "ТРИАЖ", "ПИТАТЕЛЬНЫЙ РАЦИОН", "БЫСТРОЕ ЗАЖИВЛЕНИЕ", "ФИЛЬТРАЦИЯ", "ЭКСТРЕННАЯ ПОМОЩЬ", "ПОЛЕВОЙ ГОСПИТАЛЬ", "ОБМЕН ВЕЩЕСТВ", "ГИДРАТАЦИЯ", "ЖИВУЧЕСТЬ", "ДЕТОКСИКАЦИЯ", "НЕСОКРУШИМЫЙ", "ВЫЖИВАНИЕ", "МЕДШПРИЦ", "ДОКТОР", "ХИРУРГ-ЭКСПЕРТ", "МАСТЕР МЕДИЦИНЫ", "ЧИСТАЯ КРОВЬ" },
            new string[] { "МЕХАНИК ШАССИ", "БРОНИРОВАННЫЙ ЭКИПАЖ", "ВОДИТЕЛЬ", "РЕМОНТНИК", "МОТОРИСТ", "ЗАЩИЩЁННЫЙ ПАССАЖИР", "РАЗВЕДЧИК МАРШРУТА", "ГЛАВНЫЙ МЕХАНИК", "УСИЛЕННАЯ БРОНЯ", "ЗАЩИТА ЭКИПАЖА", "КОНТРОЛЬ СТОЛКНОВЕНИЙ", "ПАССАЖИРСКИЙ ЩИТ", "НАВИГАТОР", "МОБИЛЬНАЯ КРЕПОСТЬ", "УПРАВЛЯЕМОСТЬ", "ПРОФИ-ВОДИТЕЛЬ", "СОПРОВОЖДЕНИЕ", "КОНВОЙ", "ВЫЖИВАНИЕ В ПУТИ", "МАСТЕР ЭКСПЕДИЦИЙ" },
            new string[] { "РЕМЕСЛЕННИК", "СТРОИТЕЛЬ", "ОРУЖЕЙНИК", "БЫСТРЫЕ РУКИ", "АРХИТЕКТОР", "КУЗНЕЦ", "ПЕРЕРАБОТЧИК", "ИНЖЕНЕР КОМПОНЕНТОВ", "УКРЕПИТЕЛЬ БРОНИ", "ТОЧНАЯ СБОРКА", "УТИЛИЗАТОР", "ИССЛЕДОВАТЕЛЬ", "ЛОГИСТ", "МАСТЕР-ИНЖЕНЕР", "КРЕПОСТНОЙ МАСТЕР", "МАСТЕР РЕМЕСЛА", "ЭФФЕКТИВНОСТЬ", "ПРОМЫШЛЕННИК", "МАСТЕР ПЕРЕРАБОТКИ", "ПРОМЫШЛЕННЫЙ МАСТЕР" }
        };

        private static readonly string[][] SkillDescriptions = new string[][]
        {
            new string[] { "Добыча дерева +25% за ранг.", "Добыча металлической руды +20%.", "Добыча серной руды +20%.", "При подборе ресурсов выдаётся дополнительная часть стека.", "Шанс найти бонусную древесину при рубке.", "Шанс получить металлические фрагменты с рудной жилы.", "Шанс получить фрагменты сразу при добыче руды.", "Редкий бонус HQM при добыче высококачественной руды.", "Количество HQM-руды увеличивается.", "Больше металлических фрагментов с жил.", "Дополнительная сера с серной жилы.", "Небольшой шанс бонусных взрывчатых компонентов.", "Дополнительная сера при успешной добыче.", "Шанс получить второй древесный бонус.", "Иногда древесина сопровождается углём.", "Дополнительная металлическая руда при добыче.", "Шанс найти дополнительную HQM-руду.", "Поднятый скрап увеличивается на 25%.", "При подборе иногда находится дополнительный компонент.", "Больше ткани и кожи при подборе." },
            new string[] { "Урон по NPC +12% за ранг.", "Шанс критического попадания по NPC.", "Взрывчатка наносит NPC больше урона.", "Лечение за убийство NPC.", "Бонус урона из дробовиков.", "Дополнительный урон по учёным.", "Критические попадания становятся сильнее.", "Дополнительный урон по тяжёлым учёным.", "Дополнительный урон по Bradley.", "Бонус урона из болтовок и L96.", "Увеличивает множитель критического попадания.", "Урон гранатами по NPC увеличен.", "Урон ракетами по NPC увеличен.", "Взрывчатка сильнее действует на Bradley.", "Лечение за убийство животных.", "Лечение за убийство NPC холодным оружием.", "Дополнительное лечение за убийство элитного NPC.", "Бонус урона из ПП.", "Дополнительный урон из помповых дробовиков.", "Дополнительный урон из автоматических винтовок." },
            new string[] { "Снижает получаемый урон от NPC.", "Шанс полностью погасить удар NPC.", "Пассивно снижает радиационное отравление.", "Постепенно восстанавливает здоровье.", "Усиливает лечение медицинскими предметами.", "Снижает урон от выстрелов NPC.", "Дополнительно уменьшает накопление радиации.", "Снижает урон ближних атак NPC.", "Дополнительно снижает весь урон от NPC.", "Ускоряет пассивное очищение радиации.", "Снижает радиационный урон ещё сильнее.", "Дополнительная пассивная регенерация.", "Постепенно восстанавливает калории.", "Постепенно восстанавливает воду.", "Больше лечения при использовании шприца.", "Больше лечения от аптечки.", "Усиливает лечение при низком здоровье.", "Дополнительно уменьшает урон от выстрелов NPC.", "После сильного попадания восстанавливает здоровье.", "Дополнительный шанс блокировать удар NPC." },
            new string[] { "Шанс получить дополнительный скрап с бочек.", "Шанс получить дополнительный компонент с бочек.", "Шанс не потратить патрон при выстреле.", "Увеличивает опыт за действия.", "Больше скрапа с бочек и ящиков.", "Дополнительные трубы и шестерни в трофеях.", "Дополнительный шанс сохранить патрон пистолета.", "Дополнительный скрап за убийство NPC.", "Увеличивает количество бонусного скрапа.", "Компонент за убийство NPC.", "Бонусная находка содержит больше компонентов.", "Шанс сохранить патроны винтовки.", "Дополнительный шанс сохранить боеприпас.", "Больше опыта за сбор трофеев.", "Больше опыта за разбитые бочки.", "Дополнительный шанс бонусной награды с бочек.", "Больше опыта за убийство NPC.", "Шанс получить скрап при убийстве NPC.", "Шанс получить немного HQM с трофеев.", "Дополнительный шанс случайной редкой награды." },
            new string[] { "Пассивное восстановление здоровья.", "Ускоряет постепенное лечение.", "Ускоряет снижение радиации.", "Усиливает лечение союзников шприцом.", "Постепенно восстанавливает калории.", "Дополнительное лечение от аптечки.", "Снижает радиационный урон.", "При низком здоровье пассивное лечение сильнее.", "Лечение за убийство NPC.", "Ускоряет восстановление воды.", "Ускоряет восстановление калорий и воды.", "Снижает урон NPC при низком здоровье.", "Пассивно очищает радиацию.", "Дополнительное лечение при критически низком здоровье.", "Поддерживает калории и воду, когда они падают.", "Дополнительное лечение при применении шприца.", "Усиливает лечение от аптечек.", "Больше лечения при лечении другого игрока.", "Повышает эффективность лечения на низком здоровье.", "Дополнительно уменьшает радиационное отравление." },
            new string[] { "Снижает урон, получаемый транспортом с экипажем.", "Снижает урон игроку внутри транспорта.", "Опыт за посадку за руль.", "Увеличивает стойкость корпуса транспорта.", "Дополнительный опыт за управление транспортом.", "Снижает урон пассажирам транспортного средства.", "Бонусный опыт за поездки с экипажем.", "Дополнительно снижает урон транспорту.", "Сильнее защищает водителя и пассажиров от NPC.", "Снижает урон от учёных во время поездки.", "Уменьшает урон транспорту при столкновениях.", "Дополнительная защита пассажиров.", "Опыт за длительную поездку.", "Ещё сильнее уменьшает урон транспорту.", "Снижает урон игроку при движении на машине.", "Увеличивает опыт за посадку и поездку.", "Усиливает защиту экипажа от NPC.", "Дополнительно снижает урон пассажирам.", "Пассивное лечение во время поездки.", "Дополнительная защита и опыт в транспорте." },
            new string[] { "Ускоряет изготовление любых предметов.", "Ускоряет изготовление строительных предметов.", "Ускоряет изготовление оружия и боеприпасов.", "Дополнительно уменьшает время изготовления.", "Ускоряет изготовление дверей и строительных модулей.", "Ускоряет изготовление металлических предметов.", "Больше опыта за изготовление предметов.", "Ускоряет изготовление компонентов.", "Ускоряет изготовление брони.", "Ускоряет изготовление медицинских предметов и модулей.", "Шанс получить дополнительный металл после изготовления.", "Больше опыта за изготовление изученных предметов.", "Дополнительный опыт за изготовление контейнеров и компонентов.", "Повышает опыт и немного ускоряет любой крафт.", "Ускоряет изготовление бронированных дверей и укреплений.", "Шанс получить дополнительный предмет после изготовления.", "Снижает время изготовления ещё на 4%.", "Ускоряет изготовление промышленных компонентов.", "Шанс получить бонусные компоненты после крафта.", "Сильнее ускоряет длинные предметы." }
        };

private static int GetSkillMaxRank(string id)
        {
            switch (id)
            {
                case "wood": case "dmg": case "crit": case "def": case "thorns":
                case "rad": case "scrap": case "comp": case "ammo": case "luck":
                case "med_firstaid": case "veh_mechanic": case "eng_crafter":
                    return 2;
                default: return 1;
            }
        }

        private static string GetWorkshopIdForIcon(string icon)
        {
            switch (icon)
            {
                case "axe.salvaged": case "hatchet": return "3728791737";
                case "pickaxe": return "3455336904";
                case "rifle.ak": return "2985352193";
                case "rifle.m39": return "3570766836";
                case "rifle.lr300": return "3429667556";
                case "rifle.l96": return "3607857886";
                case "rifle.bolt": return "3700910960";
                case "rifle.semiauto": return "3198691566";
                case "smg.mp5": return "3758948772";
                case "smg.thompson": return "3446582367";
                case "shotgun.pump": return "2811525217";
                case "rocket.launcher": return "2800131400";
                case "pistol.revolver": return "3758930475";
                case "coffeecan.helmet": case "heavy.plate.helmet": return "3572447897";
                case "metal.facemask": return "2282300338";
                case "roadsign.jacket": return "3572370817";
                case "roadsign.kilt": return "3577265259";
                case "metal.plate.torso": case "heavy.plate.jacket": return "3581666618";
                case "hoodie": return "3494947807";
                case "pants": return "3494948421";
                case "knife.combat": case "machete": return "3781256295";
                case "crossbow": return "3728786806";
                case "sleepingbag": return "3805708750";
                case "box.wooden": return "3806095813";
                case "furnace": return "3810046712";
                case "door.hinged.toptier": return "3013109448";
                default: return "";
            }
        }

        private static string GetWorkshopIdForSkill(string id, string fallbackIcon)
        {
            switch (id)
            {
                case "wood": return "3728791737";
                case "wood_forest": return "3719755251";
                case "wood_timber": return "3719308138";
                case "wood_ancient": return "3719755251";
                case "ore": return "3455336904";
                case "ore_vein": return "3719756222";
                case "ore_expert": return "3719309585";
                case "ore_geologist": return "3455336904";
                case "dmg": return "3788795027";
                case "dmg_hunter": return "3198691566";
                case "dmg_veteran": return "3429667556";
                case "dmg_elite": return "3570766836";
                case "crit": return "3740992337";
                case "crit_focus": return "3741056266";
                case "crit_eye": return "3741207133";
                case "crit_deadshot": return "3789383173";
                case "boom_chain": return "2800131400";
                case "bleed": return "3781339174";
                case "bleed_assault": return "3781052053";
                case "bleed_storm": return "3758948772";
                case "bleed_master": return "3672434802";
                case "def_shell": return "2282300338";
                case "def_guard": return "3572370817";
                case "def_fortress": return "3572447897";
                case "thorns": return "3572447897";
                case "thorns_counter": return "3581666618";
                case "thorns_master": return "3581666618";
                case "scrap": return "3806095813";
                case "scrap_hunter": return "2781534989";
                case "comp": return "3806095813";
                case "comp_scavenger": return "2781534989";
                case "ammo": return "2985352193";
                case "ammo_saver": return "3758930475";
                case "ammo_precision": return "3198691566";
                case "ammo_master": return "3570766836";
                case "luck": return "3810046712";
                case "med_firstaid": return "3805708750";
                case "health_regen": return "3805708750";
                case "med_triage": return "3805708750";
                case "rad_purify": return "2282300338";
                case "veh_mechanic": return "3810046712";
                case "veh_armor": return "3572447897";
                case "veh_driver": return "3429667556";
                case "veh_repair": return "3810046712";
                case "veh_explorer": return "3806095813";
                case "eng_crafter": return "3810046712";
                case "eng_builder": return "3013109448";
                case "eng_weapon": return "2985352193";
                case "eng_recycler": return "3806095813";
                case "eng_engineer": return "3810046712";
                case "eng_reinforce": return "3572370817";
                case "eng_fortress": return "3013109448";
                case "eng_logistics": return "2781534989";
                default: return GetWorkshopIdForIcon(fallbackIcon);
            }
        }

        private static void ApplyWorkbenchLayout(List<SkillNode> tree)
        {
            // Five visually separate branches per tab. Their lengths intentionally vary:
            // 5, 3, 4, 2 and 6 skills instead of the old 1-2-4-6-7 pyramid.
            int[] branchCounts = { 5, 3, 4, 2, 6 };
            int[] branchColumns = { 0, 1, 0, 1, 1 };
            int[] branchPointThresholds = { 0, 4, 8, 12, 16 };
            int[] descriptionOrderPerTab =
            {
                0, 1, 2, 3, 4, 5, 6, 7, 8, 9,
                10, 11, 12, 13, 14, 15, 16, 17, 18, 19
            };

            for (int tab = 0; tab < SkillTabCount; tab++)
            {
                List<SkillNode> nodes = tree.FindAll(x => x.Tab == tab);
                nodes.Sort((a, b) => (a.Column * 4 + a.Row).CompareTo(b.Column * 4 + b.Row));
                if (nodes.Count != NodesPerTab)
                    throw new System.InvalidOperationException("Each tab must contain exactly 20 skills.");

                int[] descriptionOrder = GetDescriptionOrder(tab);
                int[] columnTop = { 0, 0 };
                int cursor = 0;

                for (int branch = 0; branch < branchCounts.Length; branch++)
                {
                    int column = branchColumns[branch];
                    int branchTop = columnTop[column];
                    List<SkillNode> previous = new List<SkillNode>();

                    for (int row = 0; row < branchCounts[branch]; row++)
                    {
                        SkillNode node = nodes[cursor];
                        int descriptionIndex = descriptionOrder[cursor];
                        cursor++;

                        node.Branch = branch;
                        node.Column = column;
                        node.Row = row;
                        node.Max = GetSkillMaxRank(node.Id);
                        node.Title = SkillTitles[tab][descriptionIndex];
                        node.Desc = SkillDescriptions[tab][descriptionIndex];
                        node.WorkshopId = GetWorkshopIdForSkill(node.Id, node.ItemIcon);
                        node.X = column == 0 ? 0.025f : 0.515f;
                        node.Y = branchTop + 36f + row * (CardHeight + CardGap);
                        node.RequiredSpentPoints = branchPointThresholds[branch] + row * 2;
                        node.ParentId = row == 0 ? string.Empty : previous[row - 1].Id;
                        previous.Add(node);
                    }

                    columnTop[column] += 36 + branchCounts[branch] * (int)(CardHeight + CardGap) + 26;
                }

                if (cursor != NodesPerTab)
                    throw new System.InvalidOperationException("Skill layout did not place all 20 nodes.");
            }
        }

        private static int[] GetDescriptionOrder(int tab)
        {
            // Existing titles/descriptions stay assigned to the same skill IDs as before.
            switch (tab)
            {
                case 0: return new int[] { 0, 4, 13, 14, 1, 5, 15, 16, 3, 17, 18, 19, 6, 7, 8, 9, 2, 10, 11, 12 };
                case 1: return new int[] { 0, 5, 7, 8, 1, 6, 9, 10, 2, 11, 12, 13, 3, 14, 15, 16, 4, 17, 18, 19 };
                case 2: return new int[] { 0, 5, 7, 8, 2, 6, 9, 10, 3, 11, 12, 13, 4, 14, 15, 16, 1, 17, 18, 19 };
                case 3: return new int[] { 0, 4, 7, 8, 1, 5, 9, 10, 13, 14, 15, 16, 2, 6, 11, 12, 3, 17, 18, 19 };
                case 4: return new int[] { 0, 3, 7, 8, 1, 5, 11, 13, 2, 6, 12, 19, 4, 9, 10, 14, 15, 16, 17, 18 };
                case 5: return new int[] { 0, 3, 4, 7, 1, 8, 9, 13, 2, 10, 14, 15, 5, 11, 16, 17, 6, 12, 18, 19 };
                default: return new int[] { 0, 3, 7, 13, 1, 4, 8, 14, 6, 10, 11, 18, 5, 2, 9, 15, 12, 16, 17, 19 };
            }
        }

        private static List<SkillNode> BuildSkillTree()
        {
            var tree = new List<SkillNode>();

            // TAB 1 — HARVESTING: 5 lanes x 4 nodes = 20.
            AddSkillLane(tree, 0, 0, new[]
            {
                "wood|axe.salvaged|ЛЕСОРУБ|+20% к добыче дерева за ранг.",
                "wood_forest|wood|ЛЕСНОЙ МАСТЕР|Дополнительный бонус ко всей добыче.",
                "wood_timber|wood|ХОЗЯИН ЛЕСА|Усиливает общий бонус добычи.",
                "wood_ancient|wood|ДРЕВНИЙ ЛЕСОРУБ|Финальный ранг ветки добычи."
            });
            AddSkillLane(tree, 0, 1, new[]
            {
                "ore|pickaxe|ШАХТЁР|+20% к добыче руды за ранг.",
                "ore_vein|metal.ore|ЖИЛЬНЫЙ ПОИСК|Дополнительный бонус ко всей добыче.",
                "ore_expert|pickaxe|ЭКСПЕРТ РУДЫ|Усиливает общий бонус добычи.",
                "ore_geologist|hq.metal.ore|ГЕОЛОГ|Финальный ранг ветки добычи."
            });
            AddSkillLane(tree, 0, 2, new[]
            {
                "pickup|wood|СОБИРАТЕЛЬ|+30% к ресурсам, подобранным с земли.",
                "pickup_sweeper|scrap|ЧИСТИЛЬЩИК|Дополнительный бонус ко всей добыче.",
                "pickup_magnet|metal.fragments|МАГНИТ РЕСУРСОВ|Усиливает общий бонус добычи.",
                "pickup_scavenger|gears|ВЕЛИКИЙ СБОРЩИК|Финальный ранг ветки добычи."
            });
            AddSkillLane(tree, 0, 3, new[]
            {
                "smelt|metal.fragments|ПЛАВИЛЬЩИК|15% шанс получить металл при добыче руды за ранг.",
                "smelt_hot|furnace|ГОРЯЧАЯ ПЛАВКА|Дополнительный бонус ко всей добыче.",
                "smelt_fast|metal.refined|БЫСТРАЯ ПЛАВКА|Усиливает общий бонус добычи.",
                "smelt_master|metal.refined|МАСТЕР ПЛАВКИ|Финальный ранг ветки добычи."
            });
            AddSkillLane(tree, 0, 4, new[]
            {
                "sulfur|sulfur.ore|ХИМИК|+25% к добыче серной руды за ранг.",
                "sulfur_refine|sulfur|СЕРНЫЙ МАСТЕР|Дополнительный бонус ко всей добыче.",
                "sulfur_blast|explosives|ВЗРЫВЧАТЫЙ ДЕЛЕЦ|Усиливает общий бонус добычи.",
                "sulfur_master|sulfur|КОРОЛЬ СЕРЫ|Финальный ранг ветки добычи."
            });

            // TAB 2 — COMBAT.
            AddSkillLane(tree, 1, 0, new[]
            {
                "dmg|rifle.ak|ОХОТНИК НА РТ|+12% урона по NPC за ранг.",
                "dmg_hunter|rifle.semiauto|ОПЫТНЫЙ ОХОТНИК|Дополнительный урон по NPC.",
                "dmg_veteran|rifle.lr300|ВЕТЕРАН|Усиливает общий урон по NPC.",
                "dmg_elite|rifle.m39|ЭЛИТНЫЙ БОЕЦ|Финальный ранг боевой специализации."
            });
            AddSkillLane(tree, 1, 1, new[]
            {
                "crit|weapon.mod.8x.scope|СНАЙПЕР|12% шанс критического урона x1.5 за ранг.",
                "crit_focus|weapon.mod.holosight|КОНЦЕНТРАЦИЯ|Дополнительный урон по NPC.",
                "crit_eye|rifle.l96|ОРЛИНЫЙ ГЛАЗ|Усиливает общий урон по NPC.",
                "crit_deadshot|rifle.l96|СМЕРТЕЛЬНЫЙ ВЫСТРЕЛ|Финальный ранг боевой специализации."
            });
            AddSkillLane(tree, 1, 2, new[]
            {
                "boom|explosive.timed|ПОДРЫВНИК|+15% урона от взрывчатки по NPC за ранг.",
                "boom_demolition|grenade.f1|ДЕМОЛИЦИОНЩИК|Дополнительный урон по NPC.",
                "boom_chain|rocket.launcher|ЦЕПНАЯ РЕАКЦИЯ|Усиливает общий урон по NPC.",
                "boom_master|ammo.rocket.basic|МАСТЕР ВЗРЫВА|Финальный ранг боевой специализации."
            });
            AddSkillLane(tree, 1, 3, new[]
            {
                "vamp|syringe.medical|ВАМПИРИЗМ|Восстанавливает 8 HP за убийство NPC за ранг.",
                "vamp_blood|blood|ЖАЖДА КРОВИ|Дополнительный урон по NPC.",
                "vamp_reaper|knife.combat|ЖНЕЦ|Усиливает общий урон по NPC.",
                "vamp_master|syringe.medical|НЕУДЕРЖИМЫЙ|Финальный ранг боевой специализации."
            });
            AddSkillLane(tree, 1, 4, new[]
            {
                "bleed|shotgun.spas12|ШТУРМОВИК|+20% урона из дробовиков и ПП за ранг.",
                "bleed_assault|smg.mp5|ШТУРМОВИК PRO|Дополнительный урон по NPC.",
                "bleed_storm|smg.thompson|СВИНЦОВЫЙ ШТОРМ|Усиливает общий урон по NPC.",
                "bleed_master|shotgun.spas12|КОРОЛЬ ШТУРМА|Финальный ранг боевой специализации."
            });

            // TAB 3 — DEFENCE.
            AddSkillLane(tree, 2, 0, new[]
            {
                "def|metal.plate.torso|БРОНЕКОЖА|-10% входящего PvE-урона за ранг.",
                "def_shell|metal.facemask|КРЕПКАЯ ОБОЛОЧКА|Дополнительно снижает входящий PvE-урон.",
                "def_guard|heavy.plate.jacket|ЗАЩИТНИК|Усиливает защиту от NPC.",
                "def_fortress|heavy.plate.helmet|ЖИВАЯ КРЕПОСТЬ|Финальный ранг защитной специализации."
            });
            AddSkillLane(tree, 2, 1, new[]
            {
                "rad|antiradpills|АНТИРАД|Снижает накопление радиации.",
                "rad_filter|hazmatsuit|РАДИОФИЛЬТР|Дополнительно снижает радиацию.",
                "rad_control|hazmatsuit.scientist|КОНТРОЛЬ РАДИАЦИИ|Усиливает защиту от радиации.",
                "rad_master|antiradpills|РАДИАЦИОННЫЙ ИММУНИТЕТ|Финальный ранг защитной специализации."
            });
            AddSkillLane(tree, 2, 2, new[]
            {
                "regen|apple|МЕТАБОЛИЗМ|Восстанавливает голод и жажду.",
                "regen_mend|largemedkit|ВОССТАНОВЛЕНИЕ|Дополнительно снижает входящий PvE-урон.",
                "regen_nutrition|waterjug|ПИТАНИЕ|Усиливает защиту и восстановление.",
                "regen_adaptive|apple|АДАПТИВНЫЙ ОРГАНИЗМ|Финальный ранг защитной специализации."
            });
            AddSkillLane(tree, 2, 3, new[]
            {
                "meds|largemedkit|ПОЛЕВОЙ МЕДИК|Усиливает восстановление от медицинских предметов.",
                "meds_surgeon|syringe.medical|ХИРУРГ|Дополнительно снижает входящий PvE-урон.",
                "meds_trauma|largemedkit|ТРАВМАТОЛОГ|Усиливает защиту и восстановление.",
                "meds_master|syringe.medical|ГЛАВНЫЙ ВРАЧ|Финальный ранг защитной специализации."
            });
            AddSkillLane(tree, 2, 4, new[]
            {
                "thorns|heavy.plate.helmet|ТИТАН|До 15% шанс полностью погасить удар NPC.",
                "thorns_counter|metal.plate.torso|КОНТРАТАКА|Дополнительно снижает входящий PvE-урон.",
                "thorns_retaliate|knife.combat|ОТВЕТНЫЙ УДАР|Усиливает защиту от NPC.",
                "thorns_master|heavy.plate.jacket|НЕПРОБИВАЕМЫЙ|Финальный ранг защитной специализации."
            });

            // TAB 4 — LOOT AND EXPERIENCE.
            AddSkillLane(tree, 3, 0, new[]
            {
                "scrap|scrap|МАРОДЁР|Шанс получить дополнительный скрап с бочек.",
                "scrap_hunter|scrap|ОХОТНИК ЗА СКРАПОМ|Повышает шанс бонусной добычи.",
                "scrap_greed|scrap|ЖАДНОСТЬ|Усиливает шанс дополнительных трофеев.",
                "scrap_master|scrap|КОРОЛЬ СКРАПА|Финальный ранг ветки трофеев."
            });
            AddSkillLane(tree, 3, 1, new[]
            {
                "comp|gears|МЕХАНИК|Шанс получить дополнительный компонент с бочек.",
                "comp_scavenger|metalpipe|СБОРЩИК|Повышает шанс бонусной добычи.",
                "comp_technician|metalspring|ТЕХНИК|Усиливает шанс дополнительных трофеев.",
                "comp_master|gears|МАСТЕР КОМПОНЕНТОВ|Финальный ранг ветки трофеев."
            });
            AddSkillLane(tree, 3, 2, new[]
            {
                "craft|workbench3|ИНЖЕНЕР|Ускоряет изготовление предметов.",
                "craft_speed|workbench2|БЫСТРЫЕ РУКИ|Повышает скорость изготовления.",
                "craft_expert|workbench3|МАСТЕР КРАФТА|Усиливает скорость изготовления.",
                "craft_master|metal.refined|ПРОМЫШЛЕННИК|Финальный ранг ветки трофеев."
            });
            AddSkillLane(tree, 3, 3, new[]
            {
                "ammo|ammo.rifle|ЭКОНОМИЯ ПУЛЬ|До 45% шанс не потратить патрон за выстрел.",
                "ammo_saver|ammo.pistol|БЕРЕЖЛИВЫЙ СТРЕЛОК|Повышает шанс сохранить патрон.",
                "ammo_precision|ammo.rifle.hv|ТОЧНЫЙ РАСХОД|Усиливает шанс сохранения патронов.",
                "ammo_master|ammo.rifle|АРСЕНАЛЬЩИК|Финальный ранг ветки трофеев."
            });
            AddSkillLane(tree, 3, 4, new[]
            {
                "luck|supply.signal|ВЕЗУНЧИК|+25% к получаемому опыту XP за ранг.",
                "luck_coin|scrap|СЧАСТЛИВЫЙ СЛУЧАЙ|Повышает шанс бонусной добычи.",
                "luck_gold|supply.signal|ЗОЛОТАЯ УДАЧА|Дополнительный шанс получить трофеи.",
                "luck_master|supply.signal|ЛЕГЕНДА УДАЧИ|Финальный ранг ветки трофеев."
            });

            // TAB 5 — MEDICINE: new branch.
            AddSkillLane(tree, 4, 0, new[]
            {
                "med_firstaid|largemedkit|ПЕРВАЯ ПОМОЩЬ|Усиливает пассивное восстановление здоровья.",
                "med_triage|syringe.medical|ТРИАЖ|Увеличивает лечение от медицинских предметов.",
                "med_emergency|largemedkit|ЭКСТРЕННАЯ ПОМОЩЬ|Усиливает пассивное восстановление здоровья.",
                "med_field|syringe.medical|ПОЛЕВОЙ ГОСПИТАЛЬ|Финальный ранг медицинской ветки."
            });
            AddSkillLane(tree, 4, 1, new[]
            {
                "health_regen|apple|РЕГЕНЕРАЦИЯ|Постепенно восстанавливает здоровье.",
                "health_recovery|largemedkit|БЫСТРОЕ ЗАЖИВЛЕНИЕ|Усиливает пассивное восстановление здоровья.",
                "health_resilience|syringe.medical|ЖИВУЧЕСТЬ|Усиливает пассивное восстановление здоровья.",
                "health_master|metal.plate.torso|НЕСОКРУШИМЫЙ|Финальный ранг медицинской ветки."
            });
            AddSkillLane(tree, 4, 2, new[]
            {
                "rad_purify|antiradpills|ОЧИСТКА|Ускоряет снижение радиации.",
                "rad_filter_2|hazmatsuit|ФИЛЬТРАЦИЯ|Усиливает снижение радиации.",
                "rad_cleanse|antiradpills|ДЕТОКСИКАЦИЯ|Ускоряет восстановление после радиации.",
                "rad_master_2|hazmatsuit.scientist|ЧИСТАЯ КРОВЬ|Финальный ранг медицинской ветки."
            });
            AddSkillLane(tree, 4, 3, new[]
            {
                "nutrition|apple|ПИТАТЕЛЬНОСТЬ|Постепенно восстанавливает голод.",
                "metabolism|water|ОБМЕН ВЕЩЕСТВ|Постепенно восстанавливает голод и воду.",
                "hydration|waterjug|ГИДРАТАЦИЯ|Усиливает восстановление показателей.",
                "survival_master|waterjug|ЖИЗНЕСПОСОБНОСТЬ|Финальный ранг медицинской ветки."
            });
            AddSkillLane(tree, 4, 4, new[]
            {
                "medical_syringe|syringe.medical|МЕДШПРИЦ|Увеличивает лечение от медицинских предметов.",
                "medical_doctor|largemedkit|ДОКТОР|Усиливает лечение от медицинских предметов.",
                "medical_surgeon|syringe.medical|ХИРУРГ-ЭКСПЕРТ|Усиливает лечение от медицинских предметов.",
                "medical_master|largemedkit|МАСТЕР МЕДИЦИНЫ|Финальный ранг медицинской ветки."
            });

            // TAB 6 — VEHICLES: new branch.
            AddSkillLane(tree, 5, 0, new[]
            {
                "veh_mechanic|gears|МЕХАНИК|Снижает урон по транспорту с экипажем.",
                "veh_repair|metalpipe|РЕМОНТНИК|Усиливает защиту транспорта.",
                "veh_engine|vehicle.1mod.engine|МОТОРИСТ|Снижает урон по транспорту с экипажем.",
                "veh_master|gears|ГЛАВНЫЙ МЕХАНИК|Финальный ранг автомобильной ветки."
            });
            AddSkillLane(tree, 5, 1, new[]
            {
                "veh_armor|vehicle.2mod.passengers.armored|БРОНИРОВАНИЕ|Снижает урон по игроку внутри транспорта.",
                "veh_plating|metal.plate.torso|УСИЛЕННАЯ БРОНЯ|Усиливает защиту экипажа.",
                "veh_guard|heavy.plate.jacket|ЗАЩИТА ЭКИПАЖА|Снижает урон во время поездки.",
                "veh_fortress|metal.facemask|МОБИЛЬНАЯ КРЕПОСТЬ|Финальный ранг автомобильной ветки."
            });
            AddSkillLane(tree, 5, 2, new[]
            {
                "veh_driver|vehicle.1mod.cockpit.with.engine|ВОДИТЕЛЬ|Даёт опыт за управление транспортом и снижает урон в поездке.",
                "veh_control|vehicle.1mod.cockpit|КОНТРОЛЬ|Усиливает защиту экипажа.",
                "veh_handling|vehicle.2mod.passengers|УПРАВЛЯЕМОСТЬ|Снижает урон во время поездки.",
                "veh_racer|vehicle.1mod.engine|ПРОФИ-ВОДИТЕЛЬ|Финальный ранг автомобильной ветки."
            });
            AddSkillLane(tree, 5, 3, new[]
            {
                "veh_crew|sleepingbag|ЭКИПАЖ|Усиливает защиту игроков в машине.",
                "veh_passenger|metal.plate.torso|ПАССАЖИР|Снижает урон во время поездки.",
                "veh_escort|roadsign.jacket|СОПРОВОЖДЕНИЕ|Усиливает защиту игроков в машине.",
                "veh_convoy|vehicle.2mod.passengers|КОМАНДА|Финальный ранг автомобильной ветки."
            });
            AddSkillLane(tree, 5, 4, new[]
            {
                "veh_explorer|map|РАЗВЕДЧИК|Даёт опыт при посадке в транспорт.",
                "veh_route|compass|НАВИГАТОР|Снижает урон по транспорту с экипажем.",
                "veh_survival|syringe.medical|ВЫЖИВАНИЕ В ПУТИ|Усиливает защиту экипажа.",
                "veh_master_2|map|МАСТЕР ЭКСПЕДИЦИЙ|Финальный ранг автомобильной ветки."
            });

            // TAB 7 — ENGINEERING: new branch.
            AddSkillLane(tree, 6, 0, new[]
            {
                "eng_crafter|workbench1|РЕМЕСЛЕННИК|Ускоряет изготовление предметов.",
                "eng_quickhands|workbench2|БЫСТРЫЕ РУКИ|Усиливает скорость изготовления.",
                "eng_engineer|workbench3|ИНЖЕНЕР|Ускоряет изготовление предметов.",
                "eng_master|metal.refined|МАСТЕР-ИНЖЕНЕР|Финальный ранг инженерной ветки."
            });
            AddSkillLane(tree, 6, 1, new[]
            {
                "eng_builder|building.planner|СТРОИТЕЛЬ|Ускоряет изготовление предметов.",
                "eng_architect|building.planner|АРХИТЕКТОР|Усиливает скорость изготовления.",
                "eng_reinforce|metal.plate.torso|УКРЕПЛЕНИЕ|Ускоряет изготовление предметов.",
                "eng_fortress|door.hinged.toptier|КРЕПОСТЬ|Финальный ранг инженерной ветки."
            });
            AddSkillLane(tree, 6, 2, new[]
            {
                "eng_recycler|gears|ПЕРЕРАБОТЧИК|Увеличивает опыт за изготовление предметов.",
                "eng_salvage|scrap|УТИЛИЗАТОР|Усиливает скорость изготовления.",
                "eng_research|research.table|ИССЛЕДОВАТЕЛЬ|Сокращает время изготовления.",
                "eng_master_2|metal.refined|МАСТЕР ПЕРЕРАБОТКИ|Финальный ранг инженерной ветки."
            });
            AddSkillLane(tree, 6, 3, new[]
            {
                "eng_smith|metal.fragments|КУЗНЕЦ|Ускоряет изготовление предметов.",
                "eng_weapon|rifle.ak|ОРУЖЕЙНИК|Усиливает скорость изготовления.",
                "eng_precision|weapon.mod.silencer|ТОЧНАЯ СБОРКА|Сокращает время изготовления.",
                "eng_artisan|metal.refined|МАСТЕРСКОЙ ДЕЛО|Финальный ранг инженерной ветки."
            });
            AddSkillLane(tree, 6, 4, new[]
            {
                "eng_logistics|box.wooden|ЛОГИСТ|Увеличивает опыт за изготовление предметов.",
                "eng_efficiency|scrap|ЭФФЕКТИВНОСТЬ|Усиливает скорость изготовления.",
                "eng_industry|workbench3|ПРОМЫШЛЕННИК|Сокращает время изготовления.",
                "eng_master_3|metal.refined|ПРОМЫШЛЕННЫЙ МАСТЕР|Финальный ранг инженерной ветки."
            });

            ApplyWorkbenchLayout(tree);
            return tree;
        }

        private void OnServerInitialized()
        {
            try
            {
                _data = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<ulong, PlayerData>>("BerriesSkills")
                    ?? new Dictionary<ulong, PlayerData>();
            }
            catch
            {
                _data = new Dictionary<ulong, PlayerData>();
                PrintWarning("Не удалось прочитать BerriesSkills data; создано пустое хранилище. Старый файл не удаляется.");
            }

            timer.Every(5f, TickPassiveSkills);
            LoadWorkshopPreviews();
            PrintWarning("BerriesSkills 7.1.0-beta1: 7 веток верстака, 20 разных навыков в каждой; старые ID сохранены.");
        }

        private void SaveData()
        {
            Interface.Oxide.DataFileSystem.WriteObject("BerriesSkills", _data);
        }

        private void Unload()
        {
            SaveData();
            _openUi.Clear();
        }

        private void OnServerSave()
        {
            SaveData();
        }

        private PlayerData GetData(ulong id)
        {
            PlayerData data;
            if (!_data.TryGetValue(id, out data) || data == null)
            {
                data = new PlayerData();
                _data[id] = data;
            }
            if (data.Skills == null) data.Skills = new Dictionary<string, int>();
            if (data.Level < 1) data.Level = 1;
            if (data.Points < 0) data.Points = 0;
            if (data.TreeVersion < SkillTreeDataVersion)
            {
                int refunded = 0;
                foreach (SkillNode node in _tree)
                {
                    int oldRank;
                    if (!data.Skills.TryGetValue(node.Id, out oldRank)) continue;
                    int newRank = Mathf.Clamp(oldRank, 0, node.Max);
                    if (oldRank > newRank) refunded += oldRank - newRank;
                    data.Skills[node.Id] = newRank;
                }
                data.Points += refunded;
                data.TreeVersion = SkillTreeDataVersion;
                if (refunded > 0) Puts("[BerriesSkills] Tree migration refunded " + refunded + " point(s) for " + id + " after rank caps changed.");
            }
            return data;
        }

        private int GetSkill(ulong id, string skillId)
        {
            PlayerData data = GetData(id);
            int level;
            if (!data.Skills.TryGetValue(skillId, out level)) return 0;
            SkillNode node = _tree.Find(x => x.Id == skillId);
            return Mathf.Clamp(level, 0, node == null ? 3 : node.Max);
        }

        private int GetTabRank(ulong uid, int tab)
        {
            int rank = 0;
            for (int i = 0; i < _tree.Count; i++)
            {
                SkillNode node = _tree[i];
                if (node.Tab == tab) rank += GetSkill(uid, node.Id);
            }
            return rank;
        }

        private void PlayFx(BasePlayer player, string fx)
        {
            if (player != null && player.IsConnected && player.net != null && player.net.connection != null)
                EffectNetwork.Send(new Effect(fx, player, 0, Vector3.zero, Vector3.forward), player.net.connection);
        }

        private void AddXp(BasePlayer player, float amount, string activity = "general")
        {
            if (player == null || !player.userID.IsSteamId() || amount <= 0f) return;
            PlayerData data = GetData(player.userID);
            float multiplier = 1f + GetSkill(player.userID, "luck") * 0.20f;
            if (activity == "barrel")
                multiplier += GetSkill(player.userID, "craft") * 0.04f
                    + GetSkill(player.userID, "craft_speed") * 0.03f;
            else if (activity == "npc")
                multiplier += GetSkill(player.userID, "craft_master") * 0.06f;
            data.Xp += amount * Mathf.Min(1.75f, multiplier);

            bool leveled = false;
            while (data.Xp >= data.Level * 100f && data.Level < 1000)
            {
                data.Xp -= data.Level * 100f;
                data.Level++;
                data.Points += 2;
                leveled = true;
            }
            if (leveled)
            {
                PlayFx(player, "assets/prefabs/misc/xmas/presents/effects/unwrap.prefab");
                SendReply(player, "<color=#FF2A42>[Berries Skills]</color> Новый уровень: <b>" +
                    data.Level + "</b>! Очков навыков: <b>" + data.Points + "</b>. Команда: /st");
            }
        }

        [ChatCommand("st")]
        private void CmdST(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            _openUi.Add(player.userID);
            PlayFx(player, "assets/bundled/prefabs/fx/notice/loot.drag.grab.fx.prefab");
            DrawUI(player, true);
        }

        [ChatCommand("stgive")]
        private void CmdGive(BasePlayer player, string command, string[] args)
        {
            if (player == null || player.userID != OwnerUserId) return;

            GetData(player.userID).Points += 15;
            PlayFx(player, "assets/prefabs/deployable/research table/effects/research-success.prefab");
            SendReply(player, "<color=#FF2A42>[Berries Skills]</color> Выдано 15 очков навыков владельцу.");
        }

        [ConsoleCommand("berries.closeskill")]
        private void CmdClose(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null) return;
            _openUi.Remove(player.userID);
            PlayFx(player, "assets/bundled/prefabs/fx/notice/loot.drag.drop.fx.prefab");
            CuiHelper.DestroyUi(player, SkillUI);
        }

        [ConsoleCommand("berries.skilltab")]
        private void CmdTab(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || arg.Args == null || arg.Args.Length != 1) return;

            int tab;
            if (!int.TryParse(arg.Args[0], out tab)) return;
            tab = ((tab % SkillTabCount) + SkillTabCount) % SkillTabCount;
            _tab[player.userID] = tab;

            PlayFx(player, "assets/bundled/prefabs/fx/notice/loot.drag.grab.fx.prefab");
            DrawUI(player, true);
        }

        [ConsoleCommand("berries.skillreset")]
        private void CmdReset(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null) return;

            PlayerData data = GetData(player.userID);
            int refund = 0;
            foreach (KeyValuePair<string, int> entry in data.Skills)
                refund += Mathf.Max(0, entry.Value);

            data.Skills.Clear();
            data.Points += refund;
            PlayFx(player, "assets/prefabs/locks/keypad/effects/lock.code.denied.prefab");
            DrawUI(player, false);
            SendReply(player, "<color=#FF2A42>[Berries Skills]</color> Все изученные ранги сброшены. Возвращено очков: " + refund + ".");
        }

        private int GetTotalPointsSpent(ulong uid)
        {
            PlayerData data = GetData(uid);
            int total = 0;
            foreach (SkillNode node in _tree)
            {
                int rank;
                if (data.Skills.TryGetValue(node.Id, out rank))
                    total += Mathf.Clamp(rank, 0, node.Max);
            }
            return total;
        }

        private bool IsUnlocked(ulong uid, SkillNode node)
        {
            if (node == null) return false;
            if (GetTotalPointsSpent(uid) < node.RequiredSpentPoints) return false;
            if (string.IsNullOrEmpty(node.ParentId)) return true;

            SkillNode parent = _tree.Find(x => x.Id == node.ParentId);
            return parent != null && GetSkill(uid, parent.Id) >= parent.Max;
        }

        [ConsoleCommand("berries.skillup")]
        private void CmdUp(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player == null || arg.Args == null || arg.Args.Length != 1) return;

            SkillNode node = _tree.Find(x => x.Id == arg.Args[0]);
            if (node == null) return;

            PlayerData data = GetData(player.userID);
            int current = GetSkill(player.userID, node.Id);
            if (data.Points <= 0 || current >= node.Max || !IsUnlocked(player.userID, node)) return;

            data.Points--;
            data.Skills[node.Id] = current + 1;
            PlayFx(player, "assets/prefabs/deployable/research table/effects/research-success.prefab");

            List<SkillNode> tabNodes = _tree.FindAll(x => x.Tab == node.Tab);
            bool tabDone = true;
            for (int i = 0; i < tabNodes.Count; i++)
            {
                if (GetSkill(player.userID, tabNodes[i].Id) < tabNodes[i].Max)
                {
                    tabDone = false;
                    break;
                }
            }

            if (tabDone)
            {
                _tab[player.userID] = (node.Tab + 1) % SkillTabCount;
                PlayFx(player, "assets/prefabs/misc/xmas/presents/effects/unwrap.prefab");
                SendReply(player, "<color=#FF2A42>[Berries Skills]</color> Специализация полностью изучена! Открыта следующая ветка.");
                DrawUI(player, true);
                return;
            }

            DrawUI(player, false);
        }

        private void DrawUI(BasePlayer player, bool animate)
        {
            if (player == null || !player.IsConnected) return;

            CuiHelper.DestroyUi(player, SkillUI);
            PlayerData data = GetData(player.userID);
            int currentTab = _tab.ContainsKey(player.userID) ? _tab[player.userID] : 0;
            var ui = new CuiElementContainer();

            float fade = animate ? 0.18f : 0f;
            ui.Add(new CuiPanel
            {
                Image = { Color = "0.008 0.009 0.014 0.91", FadeIn = fade },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" },
                CursorEnabled = true
            }, "Overlay", SkillUI);

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.72 0.035 0.085 0.30", FadeIn = fade },
                RectTransform = { AnchorMin = "0.145 0.055", AnchorMax = "0.855 0.945" }
            }, SkillUI);

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.035 0.039 0.049 0.995", FadeIn = fade },
                RectTransform = { AnchorMin = "0.15 0.06", AnchorMax = "0.85 0.94" }
            }, SkillUI, SkillUI + "_Main");

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.82 0.035 0.09 1" },
                RectTransform = { AnchorMin = "0 0.988", AnchorMax = "0.30 1" }
            }, SkillUI + "_Main");

            ui.Add(new CuiLabel
            {
                Text = { Text = "BERRIES  /  <color=#FF304D>SKILL TREE</color>", FontSize = 20, Align = TextAnchor.MiddleLeft, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.03 0.91", AnchorMax = "0.35 0.985" }
            }, SkillUI + "_Main");

            ui.Add(new CuiPanel
            {
                Image = { Color = "0.12 0.125 0.15 1" },
                RectTransform = { AnchorMin = "0.37 0.925", AnchorMax = "0.66 0.97" }
            }, SkillUI + "_Main", SkillUI + "_XP");

            float xpPercent = Mathf.Clamp01(data.Xp / Mathf.Max(1f, data.Level * 100f));
            if (xpPercent > 0.001f)
            {
                ui.Add(new CuiPanel
                {
                    Image = { Color = "0.84 0.045 0.11 1" },
                    RectTransform = { AnchorMin = "0 0", AnchorMax = xpPercent.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1" }
                }, SkillUI + "_XP");
            }

            ui.Add(new CuiLabel
            {
                Text = { Text = "УРОВЕНЬ " + data.Level + "  •  " + Mathf.FloorToInt(data.Xp) + "/" + (data.Level * 100) + " XP", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0 0", AnchorMax = "1 1" }
            }, SkillUI + "_XP");

            ui.Add(new CuiLabel
            {
                Text = { Text = "ОЧКИ: <color=#FF304D><b>" + data.Points + "</b></color>", FontSize = 14, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" },
                RectTransform = { AnchorMin = "0.675 0.915", AnchorMax = "0.805 0.98" }
            }, SkillUI + "_Main");

            ui.Add(new CuiButton
            {
                Button = { Command = "berries.skillreset", Color = "0.17 0.075 0.09 1" },
                RectTransform = { AnchorMin = "0.815 0.925", AnchorMax = "0.925 0.97" },
                Text = { Text = "СБРОС", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "1 0.45 0.50 1" }
            }, SkillUI + "_Main");

            ui.Add(new CuiButton
            {
                Button = { Command = "berries.closeskill", Color = "0.78 0.035 0.085 1" },
                RectTransform = { AnchorMin = "0.94 0.925", AnchorMax = "0.975 0.97" },
                Text = { Text = "✕", FontSize = 13, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
            }, SkillUI + "_Main");

            string[] tabNames = { "ДОБЫЧА", "БОЙ", "ЗАЩИТА", "ТРОФЕИ", "МЕДИЦИНА", "ТЕХНИКА", "ИНЖЕНЕРИЯ" };
            for (int tab = 0; tab < SkillTabCount; tab++)
            {
                float x0 = 0.024f + tab * 0.136f;
                bool selected = tab == currentTab;
                ui.Add(new CuiButton
                {
                    Button = { Command = "berries.skilltab " + tab, Color = selected ? "0.72 0.035 0.085 1" : "0.10 0.105 0.125 1" },
                    RectTransform = { AnchorMin = x0.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 0.835", AnchorMax = (x0 + 0.128f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 0.89" },
                    Text = { Text = tabNames[tab], FontSize = 9, Align = TextAnchor.MiddleCenter, Color = selected ? "1 1 1 1" : "0.72 0.74 0.79 1" }
                }, SkillUI + "_Main");
            }

            List<SkillNode> nodes = _tree.FindAll(x => x.Tab == currentTab);
            int totalRanks = 0;
            int completed = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                int level = GetSkill(player.userID, nodes[i].Id);
                totalRanks += level;
                if (level >= nodes[i].Max) completed++;
            }

            ui.Add(new CuiLabel
            {
                Text = { Text = tabNames[currentTab] + "  /  " + nodes.Count + " УЗЛОВ  /  " + completed + " ИЗУЧЕНО  /  РАНГОВ " + totalRanks, FontSize = 10, Align = TextAnchor.MiddleLeft, Color = "0.68 0.71 0.77 1" },
                RectTransform = { AnchorMin = "0.025 0.785", AnchorMax = "0.975 0.82" }
            }, SkillUI + "_Main");

            string scrollId = SkillUI + "_Scroll";
            const int contentHeight = 1810;
            ui.Add(new CuiElement
            {
                Name = scrollId,
                Parent = SkillUI + "_Main",
                Components =
                {
                    new CuiNeedsCursorComponent(),
                    new CuiImageComponent { Color = "0.018 0.021 0.028 0.98" },
                    new CuiScrollViewComponent
                    {
                        ContentTransform = new CuiRectTransform
                        {
                            AnchorMin = "0 0.99",
                            AnchorMax = "1 0.99",
                            OffsetMin = "0 -" + contentHeight,
                            OffsetMax = "0 0",
                            Pivot = "0.5 1"
                        },
                        Vertical = true,
                        Horizontal = false,
                        MovementType = ScrollRect.MovementType.Clamped,
                        Elasticity = 0.18f,
                        Inertia = true,
                        DecelerationRate = 0.25f,
                        ScrollSensitivity = 42f,
                        VerticalScrollbar = new CuiScrollbar { AutoHide = false, Size = 16 }
                    },
                    new CuiRectTransformComponent
                    {
                        AnchorMin = "0.025 0.115",
                        AnchorMax = "0.975 0.765",
                        Pivot = "0.5 1"
                    }
                }
            });

            string contentId = scrollId + "___Content";
            string[] branchNames =
            {
                "ОСНОВНАЯ СПЕЦИАЛИЗАЦИЯ",
                "ТАКТИЧЕСКАЯ ВЕТКА",
                "ПОДДЕРЖКА",
                "ПРОФЕССИОНАЛЬНАЯ ВЕТКА",
                "МАСТЕРСКАЯ ВЕТКА"
            };
            int[] branchCounts = { 5, 3, 4, 2, 6 };
            int[] branchColumns = { 0, 1, 0, 1, 1 };
            int[] columnTop = { 0, 0 };

            for (int branch = 0; branch < branchCounts.Length; branch++)
            {
                int column = branchColumns[branch];
                float x = column == 0 ? 0.025f : 0.515f;
                int top = columnTop[column];

                ui.Add(new CuiLabel
                {
                    Text =
                    {
                        Text = "<color=#FF304D>" + (branch + 1).ToString("00") + "</color>  " + branchNames[branch] +
                               "  <color=#777D89>• " + branchCounts[branch] + " НАВЫКОВ</color>",
                        FontSize = 12,
                        Align = TextAnchor.MiddleLeft,
                        Color = "0.92 0.93 0.96 1"
                    },
                    RectTransform =
                    {
                        AnchorMin = x.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        AnchorMax = (x + CardWidth).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        OffsetMin = "0 -" + (top + 31),
                        OffsetMax = "0 -" + top
                    }
                }, contentId);

                // A vertical rail visually connects each independent branch without forming a pyramid.
                ui.Add(new CuiPanel
                {
                    Image = { Color = "0.45 0.08 0.13 0.8" },
                    RectTransform =
                    {
                        AnchorMin = (x + 0.006f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        AnchorMax = (x + 0.009f).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        OffsetMin = "0 -" + (top + 38 + branchCounts[branch] * (CardHeight + CardGap)),
                        OffsetMax = "0 -" + (top + 34)
                    }
                }, contentId);

                columnTop[column] += 36 + branchCounts[branch] * (int)(CardHeight + CardGap) + 26;
            }

            foreach (SkillNode node in nodes)
            {
                int current = GetSkill(player.userID, node.Id);
                bool unlocked = IsUnlocked(player.userID, node);
                bool maxed = current >= node.Max;
                string cardId = SkillUI + "_Node_" + node.Id;

                string cardColor = maxed ? "0.075 0.15 0.105 0.99" :
                    (unlocked ? "0.095 0.105 0.13 0.99" : "0.060 0.064 0.078 0.97");
                string stripeColor = maxed ? "0.20 0.78 0.38 1" :
                    (unlocked ? "0.83 0.045 0.11 1" : "0.20 0.21 0.25 1");

                ui.Add(new CuiPanel
                {
                    Image = { Color = cardColor, FadeIn = fade },
                    RectTransform =
                    {
                        AnchorMin = node.X.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        AnchorMax = (node.X + CardWidth).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " 1",
                        OffsetMin = "0 -" + (node.Y + CardHeight),
                        OffsetMax = "0 -" + node.Y
                    }
                }, contentId, cardId);

                ui.Add(new CuiPanel
                {
                    Image = { Color = stripeColor },
                    RectTransform = { AnchorMin = "0 0", AnchorMax = "0.014 1" }
                }, cardId);

                string workshopUrl;
                if (!string.IsNullOrEmpty(node.WorkshopId) &&
                    _workshopPreviewUrls.TryGetValue(node.WorkshopId, out workshopUrl))
                {
                    ui.Add(new CuiElement
                    {
                        Parent = cardId,
                        Components =
                        {
                            new CuiRawImageComponent
                            {
                                Url = workshopUrl,
                                Color = unlocked ? "1 1 1 1" : "0.42 0.43 0.48 0.8"
                            },
                            new CuiRectTransformComponent
                            {
                                AnchorMin = "0.025 0.17",
                                AnchorMax = "0.245 0.91"
                            }
                        }
                    });
                }
                else
                {
                    ItemDefinition itemDef = ItemManager.FindItemDefinition(node.ItemIcon);
                    if (itemDef != null)
                    {
                        ui.Add(new CuiElement
                        {
                            Parent = cardId,
                            Components =
                            {
                                new CuiImageComponent
                                {
                                    ItemId = itemDef.itemid,
                                    Color = unlocked ? "1 1 1 1" : "0.42 0.43 0.48 0.8"
                                },
                                new CuiRectTransformComponent
                                {
                                    AnchorMin = "0.025 0.17",
                                    AnchorMax = "0.245 0.91"
                                }
                            }
                        });
                    }
                }

                ui.Add(new CuiLabel
                {
                    Text =
                    {
                        Text = node.Title,
                        FontSize = 13,
                        Align = TextAnchor.MiddleLeft,
                        Color = unlocked ? "1 1 1 1" : "0.50 0.52 0.57 1"
                    },
                    RectTransform = { AnchorMin = "0.275 0.69", AnchorMax = "0.80 0.96" }
                }, cardId);

                ui.Add(new CuiLabel
                {
                    Text =
                    {
                        Text = current + "/" + node.Max,
                        FontSize = 12,
                        Align = TextAnchor.MiddleRight,
                        Color = maxed ? "0.30 0.95 0.50 1" : "1 0.40 0.48 1"
                    },
                    RectTransform = { AnchorMin = "0.80 0.69", AnchorMax = "0.97 0.96" }
                }, cardId);

                ui.Add(new CuiLabel
                {
                    Text =
                    {
                        Text = node.Desc + "  <color=#B2B7C2>Открытие: " +
                               node.RequiredSpentPoints + " очков вложено</color>",
                        FontSize = 10,
                        Align = TextAnchor.UpperLeft,
                        Color = unlocked ? "0.80 0.82 0.87 1" : "0.42 0.44 0.49 1"
                    },
                    RectTransform = { AnchorMin = "0.275 0.36", AnchorMax = "0.97 0.69" }
                }, cardId);

                string buttonText = maxed ? "ИЗУЧЕНО" :
                    (!unlocked ? "ЗАБЛОКИРОВАНО" : (data.Points > 0 ? "+ ИЗУЧИТЬ" : "НЕТ ОЧКОВ"));
                string buttonColor = maxed ? "0.13 0.38 0.22 1" :
                    (unlocked && data.Points > 0 ? "0.68 0.035 0.085 1" : "0.14 0.15 0.18 1");
                string command = unlocked && !maxed && data.Points > 0 ? "berries.skillup " + node.Id : "";

                ui.Add(new CuiButton
                {
                    Button = { Command = command, Color = buttonColor },
                    RectTransform = { AnchorMin = "0.275 0.08", AnchorMax = "0.97 0.31" },
                    Text = { Text = buttonText, FontSize = 10, Align = TextAnchor.MiddleCenter, Color = "1 1 1 1" }
                }, cardId);
            }

            ui.Add(new CuiLabel
            {
                Text =
                {
                    Text = "5 независимых веток разной длины. Новые ветки открываются за вложенные очки; следующий узел требует максимального ранга родительского навыка.",
                    FontSize = 9,
                    Align = TextAnchor.MiddleLeft,
                    Color = "0.56 0.59 0.65 1"
                },
                RectTransform = { AnchorMin = "0.025 0.035", AnchorMax = "0.975 0.09" }
            }, SkillUI + "_Main");

            CuiHelper.AddUi(player, ui);
        }

        private void AddTreeLine(CuiElementContainer ui, float x1, float y1, float x2, float y2, bool active, float fade)
        {
            const float thickness = 0.0045f;
            float minX = Mathf.Min(x1, x2), maxX = Mathf.Max(x1, x2);
            float minY = Mathf.Min(y1, y2), maxY = Mathf.Max(y1, y2);
            if (Mathf.Abs(x2 - x1) < 0.0001f) { minX -= thickness * 0.5f; maxX += thickness * 0.5f; }
            else { minY -= thickness * 0.5f; maxY += thickness * 0.5f; }
            ui.Add(new CuiPanel
            {
                Image = { Color = active ? "0.86 0.045 0.12 0.95" : "0.22 0.23 0.27 0.95", FadeIn = fade },
                RectTransform =
                {
                    AnchorMin = minX.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + minY.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture),
                    AnchorMax = maxX.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " " + maxY.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)
                }
            }, SkillUI + "_Main");
        }

        private void LoadWorkshopPreviews()
        {
            string[] ids =
            {
                "3728791737", "3719755251", "3719308138", "3455336904", "3719756222",
                "3719309585", "2985352193", "3788795027", "3198691566", "3429667556",
                "3570766836", "3740992337", "3741056266", "3741207133", "3789383173",
                "2800131400", "3781339174", "3781052053", "3758948772", "3672434802",
                "2282300338", "3572370817", "3572447897", "3581666618", "3806095813",
                "2781534989", "3810046712", "3805708750", "3013109448", "3758930475",
                "2811525217", "3671949974", "3671954165", "3732701417", "3732837148",
                "3741207133", "3805164876", "3772898230", "3797389807", "3809617320",
                "3701501983", "3701563332", "3789526033", "3789228582", "3789570778",
                "3686435536", "3781460922", "3781244590", "3732499841", "3429667556",
                "3607857886", "3700910960", "3446582367", "3577265259", "3494947807",
                "3494948421", "3781256295", "3728786806"
            };
            StringBuilder body = new StringBuilder();
            body.Append("itemcount=").Append(ids.Length);
            for (int i = 0; i < ids.Length; i++)
                body.Append("&publishedfileids[").Append(i).Append("]=").Append(ids[i]);
            webrequest.Enqueue("https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/",
                body.ToString(), (code, response) =>
                {
                    if (code != 200 || string.IsNullOrEmpty(response))
                    {
                        PrintWarning("[BerriesSkills] Steam Workshop preview request failed; native item icons remain as fallback.");
                        return;
                    }
                    try
                    {
                        JObject root = JObject.Parse(response);
                        JToken responseToken = root["response"];
                        JArray details = responseToken == null ? null : responseToken["publishedfiledetails"] as JArray;
                        if (details == null) return;
                        for (int i = 0; i < details.Count; i++)
                        {
                            JToken entry = details[i];
                            string id = entry == null ? null : (string)entry["publishedfileid"];
                            string url = entry == null ? null : (string)entry["preview_url"];
                            int resultCode = entry == null ? 0 : (int?)entry["result"] ?? 0;
                            if (resultCode == 1 && !string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(url) &&
                                (url.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase) ||
                                 url.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase)))
                                _workshopPreviewUrls[id] = url;
                        }
                        Puts("[BerriesSkills] Steam Workshop previews loaded: " + _workshopPreviewUrls.Count + "/" + ids.Length + ".");
                        foreach (BasePlayer player in BasePlayer.activePlayerList)
                            if (player != null && _openUi.Contains(player.userID)) DrawUI(player, false);
                    }
                    catch (System.Exception ex)
                    {
                        PrintWarning("[BerriesSkills] Workshop preview response could not be parsed: " + ex.Message);
                    }
                }, this, RequestMethod.POST);
        }

        private static float GetHorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void TickPassiveSkills()
        {
            foreach (BasePlayer player in BasePlayer.activePlayerList)
            {
                if (player == null || !player.IsConnected || player.IsDead()) continue;
                ulong uid = player.userID;

                BaseMountable currentMount = player.GetMounted();
                BaseVehicle currentVehicle = currentMount == null ? null : currentMount.GetComponentInParent<BaseVehicle>();
                int travelRank = GetSkill(uid, "veh_explorer") + GetSkill(uid, "veh_route") + GetSkill(uid, "veh_master_2");
                if (currentVehicle != null && travelRank > 0)
                {
                    Vector3 currentPosition = currentVehicle.transform.position;
                    Vector3 previousPosition;
                    if (!_vehicleTravelPositions.TryGetValue(uid, out previousPosition))
                        _vehicleTravelPositions[uid] = currentPosition;
                    else if (GetHorizontalDistance(previousPosition, currentPosition) >= 25f)
                    {
                        _vehicleTravelPositions[uid] = currentPosition;
                        float now = UnityEngine.Time.realtimeSinceStartup;
                        float lastXp;
                        if (!_vehicleTravelXpCooldown.TryGetValue(uid, out lastXp) || now - lastXp >= 60f)
                        {
                            _vehicleTravelXpCooldown[uid] = now;
                            float travelXp = GetSkill(uid, "veh_explorer") * 6f
                                + GetSkill(uid, "veh_route") * 8f + GetSkill(uid, "veh_master_2") * 4f;
                            AddXp(player, travelXp, "vehicle");
                        }
                    }
                }
                else
                {
                    _vehicleTravelPositions.Remove(uid);
                }

                float heal = GetSkill(uid, "med_firstaid") * 0.35f
                    + GetSkill(uid, "health_regen") * 0.20f
                    + GetSkill(uid, "regen") * 0.15f
                    + GetSkill(uid, "regen_mend") * 0.20f;
                if (player.health < 40f)
                    heal += GetSkill(uid, "med_emergency") * 0.45f
                        + GetSkill(uid, "health_master") * 0.35f;
                if (player.GetMounted() != null)
                    heal += GetSkill(uid, "veh_survival") * 0.25f;
                if (heal > 0f) player.Heal(Mathf.Min(2f, heal));

                if (player.metabolism != null)
                {
                    int radRank = GetSkill(uid, "rad") + GetSkill(uid, "rad_filter")
                        + GetSkill(uid, "rad_control") + GetSkill(uid, "rad_master")
                        + GetSkill(uid, "rad_purify") + GetSkill(uid, "rad_filter_2")
                        + GetSkill(uid, "rad_cleanse") + GetSkill(uid, "rad_master_2");
                    if (radRank > 0)
                    {
                        float reduction = 0.06f + radRank * 0.04f;
                        player.metabolism.radiation_poison.value = Mathf.Max(
                            0f, player.metabolism.radiation_poison.value - reduction);
                    }

                    float calories = GetSkill(uid, "nutrition") * 0.7f
                        + GetSkill(uid, "regen_nutrition") * 0.6f
                        + GetSkill(uid, "survival_master") * 0.5f;
                    float hydration = GetSkill(uid, "metabolism") * 0.7f
                        + GetSkill(uid, "hydration") * 0.8f
                        + GetSkill(uid, "regen_adaptive") * 0.6f
                        + GetSkill(uid, "survival_master") * 0.5f;
                    player.metabolism.calories.value = Mathf.Min(500f, player.metabolism.calories.value + calories);
                    player.metabolism.hydration.value = Mathf.Min(250f, player.metabolism.hydration.value + hydration);
                }
            }
        }

        private void OnDispenserGather(ResourceDispenser dispenser, BaseEntity entity, Item item)
        {
            BasePlayer player = entity as BasePlayer;
            if (player == null || item == null || item.info == null) return;
            ulong uid = player.userID;
            string name = item.info.shortname;
            float multiplier = 1f;

            if (name == "wood")
            {
                multiplier += GetSkill(uid, "wood") * 0.25f;
                multiplier += GetSkill(uid, "wood_forest") * 0.10f;
                if (GetSkill(uid, "wood_timber") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.18f)
                    GiveSkillItem(player, "wood", UnityEngine.Random.Range(20, 51));
                if (GetSkill(uid, "wood_ancient") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.10f)
                    GiveSkillItem(player, "charcoal", UnityEngine.Random.Range(5, 16));
            }
            else if (name == "metal.ore")
            {
                multiplier += GetSkill(uid, "ore") * 0.20f + GetSkill(uid, "ore_expert") * 0.10f;
                if (GetSkill(uid, "ore_vein") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.20f)
                    GiveSkillItem(player, "metal.fragments", UnityEngine.Random.Range(8, 21));
                if (GetSkill(uid, "smelt") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.15f)
                    GiveSkillItem(player, "metal.fragments", UnityEngine.Random.Range(5, 16));
            }
            else if (name == "sulfur.ore")
            {
                multiplier += GetSkill(uid, "sulfur") * 0.20f + GetSkill(uid, "sulfur_refine") * 0.12f
                    + GetSkill(uid, "sulfur_master") * 0.10f;
                if (GetSkill(uid, "sulfur_blast") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.08f)
                    GiveSkillItem(player, "gunpowder", UnityEngine.Random.Range(20, 41));
            }
            else if (name == "hq.metal.ore")
            {
                multiplier += GetSkill(uid, "smelt_fast") * 0.25f;
                if (GetSkill(uid, "smelt_hot") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.07f)
                    GiveSkillItem(player, "metal.refined", 1);
                if (GetSkill(uid, "ore_geologist") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.15f)
                    GiveSkillItem(player, "hq.metal.ore", 1);
            }

            if (multiplier > 1f)
                item.amount = Mathf.Max(1, Mathf.CeilToInt(item.amount * multiplier));
            if (name == "metal.ore" && GetSkill(uid, "smelt_master") > 0 &&
                UnityEngine.Random.Range(0f, 1f) < 0.20f * GetSkill(uid, "smelt_master"))
                GiveSkillItem(player, "metal.fragments", UnityEngine.Random.Range(10, 26) * GetSkill(uid, "smelt_master"));
            AddXp(player, 10f, "harvest");
        }

        private object OnItemPickup(Item item, BasePlayer player)
        {
            if (item == null || item.info == null || player == null) return null;
            ulong uid = player.userID;
            string name = item.info.shortname;
            bool resource = name == "wood" || name == "stones" || name == "metal.fragments" ||
                name == "metal.refined" || name == "sulfur" || name == "sulfur.ore" ||
                name == "metal.ore" || name == "hq.metal.ore" || name == "scrap" ||
                name == "cloth" || name == "leather" || name == "lowgradefuel";
            if (!resource) return null;

            float multiplier = 1f + GetSkill(uid, "pickup") * 0.20f;
            if (name == "scrap") multiplier += GetSkill(uid, "pickup_sweeper") * 0.25f;
            if (name == "cloth" || name == "leather") multiplier += GetSkill(uid, "pickup_scavenger") * 0.25f;
            int extraAmount = Mathf.CeilToInt(item.amount * (multiplier - 1f));
            if (extraAmount > 0)
            {
                Item extra = ItemManager.CreateByItemID(item.info.itemid, extraAmount, item.skin);
                if (extra != null) player.GiveItem(extra);
            }

            if (GetSkill(uid, "pickup_magnet") > 0 &&
                (name == "metal.fragments" || name == "metal.refined" || name == "gears" || name == "metalpipe") &&
                UnityEngine.Random.Range(0f, 1f) < 0.12f)
            {
                string[] components = { "gears", "metalpipe", "metalspring", "sewingkit", "sheetmetal" };
                GiveSkillItem(player, components[UnityEngine.Random.Range(0, components.Length)], 1);
            }
            return null;
        }

        private void GiveSkillItem(BasePlayer player, string shortname, int amount)
        {
            if (player == null || amount <= 0) return;
            Item item = ItemManager.CreateByName(shortname, amount);
            if (item != null) player.GiveItem(item);
        }

        private void GrantBonusLoot(BasePlayer player, bool fromBarrel)
        {
            if (player == null) return;
            ulong uid = player.userID;
            if (fromBarrel)
            {
                float scrapChance = GetSkill(uid, "scrap") * 0.18f
                    + GetSkill(uid, "scrap_hunter") * 0.16f
                    + GetSkill(uid, "craft_expert") * 0.05f;
                float componentChance = GetSkill(uid, "comp") * 0.15f
                    + GetSkill(uid, "comp_scavenger") * 0.12f
                    + GetSkill(uid, "comp_master") * 0.08f;
                if (UnityEngine.Random.Range(0f, 1f) < Mathf.Min(0.75f, scrapChance))
                    GiveSkillItem(player, "scrap", UnityEngine.Random.Range(3, 10) + GetSkill(uid, "scrap_master") * 3);
                if (UnityEngine.Random.Range(0f, 1f) < Mathf.Min(0.65f, componentChance))
                {
                    string[] components = { "gears", "metalpipe", "metalspring", "sewingkit", "sheetmetal", "rope", "metalblade" };
                    string reward = components[UnityEngine.Random.Range(0, components.Length)];
                    GiveSkillItem(player, reward, 1 + GetSkill(uid, "comp_master"));
                }
            }
            else
            {
                float scrapChance = GetSkill(uid, "scrap_greed") * 0.16f + GetSkill(uid, "luck_coin") * 0.08f;
                if (UnityEngine.Random.Range(0f, 1f) < scrapChance)
                    GiveSkillItem(player, "scrap", UnityEngine.Random.Range(2, 6) + GetSkill(uid, "scrap_master") * 2);
                float compChance = GetSkill(uid, "comp_technician") * 0.12f + GetSkill(uid, "comp_master") * 0.08f;
                if (UnityEngine.Random.Range(0f, 1f) < compChance)
                {
                    string[] rewards = { "gears", "metalpipe", "metalspring", "sewingkit", "sheetmetal" };
                    GiveSkillItem(player, rewards[UnityEngine.Random.Range(0, rewards.Length)], 1);
                }
                if (GetSkill(uid, "luck_gold") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.05f)
                    GiveSkillItem(player, "metal.refined", 1);
                if (GetSkill(uid, "luck_master") > 0 && UnityEngine.Random.Range(0f, 1f) < 0.025f)
                    GiveSkillItem(player, "supply.signal", 1);
            }
        }

        private void OnEntityDeath(BaseCombatEntity entity, HitInfo info)
        {
            BasePlayer player = info == null ? null : info.InitiatorPlayer;
            if (player == null || !player.userID.IsSteamId() || entity == null) return;
            ulong uid = player.userID;

            if (entity is NPCPlayer || entity is BaseAnimalNPC || entity is BradleyAPC)
            {
                AddXp(player, entity is BradleyAPC ? 110f : 65f, "npc");
                bool animal = entity is BaseAnimalNPC;
                bool scientist = entity is NPCPlayer && !string.IsNullOrEmpty(entity.ShortPrefabName) && entity.ShortPrefabName.Contains("scientist");
                int heal = GetSkill(uid, "vamp") * 6;
                if (animal) heal += GetSkill(uid, "vamp_blood") * 5;
                Item held = player.GetActiveItem();
                string weapon = held == null || held.info == null ? "" : held.info.shortname;
                if (weapon.Contains("knife") || weapon.Contains("machete") || weapon.Contains("sword"))
                    heal += GetSkill(uid, "vamp_reaper") * 5;
                if (scientist && (entity.ShortPrefabName.Contains("heavy") || entity.ShortPrefabName.Contains("oilrig")))
                    heal += GetSkill(uid, "vamp_master") * 8;
                if (GetSkill(uid, "med_field") > 0) heal += GetSkill(uid, "med_field") * 3;
                if (heal > 0) player.Heal(heal);
                GrantBonusLoot(player, false);
            }
            else if (!string.IsNullOrEmpty(entity.ShortPrefabName) && entity.ShortPrefabName.Contains("barrel"))
            {
                AddXp(player, 25f, "barrel");
                GrantBonusLoot(player, true);
            }
        }

        private bool IsNpcOrAnimal(BaseCombatEntity entity)
        {
            return entity is NPCPlayer || entity is BaseAnimalNPC;
        }

        private void OnEntityTakeDamage(BaseCombatEntity entity, HitInfo info)
        {
            if (entity == null || info == null) return;
            BasePlayer attacker = info.InitiatorPlayer;
            BasePlayer victim = entity as BasePlayer;
            BaseCombatEntity source = info.Initiator as BaseCombatEntity;
            bool npcAttack = source != null && IsNpcOrAnimal(source);
            bool bradleyTarget = entity is BradleyAPC;
            bool scientistTarget = entity is NPCPlayer && !string.IsNullOrEmpty(entity.ShortPrefabName) && entity.ShortPrefabName.Contains("scientist");
            bool heavyScientistTarget = scientistTarget && entity.ShortPrefabName.Contains("heavy");
            bool combatTarget = IsNpcOrAnimal(entity) || bradleyTarget;

            if (attacker != null && attacker.userID.IsSteamId() && combatTarget)
            {
                ulong uid = attacker.userID;
                Item held = attacker.GetActiveItem();
                string weapon = held == null || held.info == null ? "" : held.info.shortname;
                float multiplier = 1f + GetSkill(uid, "dmg") * 0.12f;
                if (scientistTarget) multiplier += GetSkill(uid, "dmg_hunter") * 0.08f;
                if (heavyScientistTarget) multiplier += GetSkill(uid, "dmg_veteran") * 0.10f;
                if (bradleyTarget) multiplier += GetSkill(uid, "dmg_elite") * 0.10f;

                bool explosive = weapon.Contains("explosive") || weapon.Contains("rocket") || weapon.Contains("grenade");
                if (explosive) multiplier += GetSkill(uid, "boom") * 0.12f;
                if (weapon.Contains("grenade")) multiplier += GetSkill(uid, "boom_demolition") * 0.12f;
                if (weapon.Contains("rocket")) multiplier += GetSkill(uid, "boom_chain") * 0.12f;
                if (bradleyTarget && explosive) multiplier += GetSkill(uid, "boom_master") * 0.15f;

                if (weapon.StartsWith("shotgun."))
                    multiplier += GetSkill(uid, "bleed") * 0.10f + GetSkill(uid, "bleed_storm") * 0.12f;
                if (weapon.StartsWith("smg.")) multiplier += GetSkill(uid, "bleed_assault") * 0.12f;
                if (weapon.StartsWith("rifle.ak") || weapon.StartsWith("rifle.lr300") || weapon.StartsWith("rifle.m39"))
                    multiplier += GetSkill(uid, "bleed_master") * 0.10f;
                if (weapon.StartsWith("rifle.bolt") || weapon.StartsWith("rifle.l96") || weapon.StartsWith("bow.") || weapon.StartsWith("crossbow"))
                    multiplier += GetSkill(uid, "crit_eye") * 0.12f;

                info.damageTypes.ScaleAll(multiplier);
                int criticalChance = GetSkill(uid, "crit") * 12 + GetSkill(uid, "crit_focus") * 6;
                if (criticalChance > 0 && UnityEngine.Random.Range(0, 100) < criticalChance)
                    info.damageTypes.ScaleAll(1.45f + GetSkill(uid, "crit_deadshot") * 0.20f);
            }

            if (victim != null && victim.userID.IsSteamId() && npcAttack)
            {
                ulong uid = victim.userID;
                float reduction = GetSkill(uid, "def") * 0.10f
                    + GetSkill(uid, "def_fortress") * 0.07f
                    + GetSkill(uid, "def_guard") * 0.06f;
                if (info.damageTypes.Get(Rust.DamageType.Bullet) > 0f)
                    reduction += GetSkill(uid, "def_shell") * 0.08f + GetSkill(uid, "thorns_counter") * 0.05f;
                if (victim.health < 40f)
                    reduction += GetSkill(uid, "health_resilience") * 0.08f
                        + GetSkill(uid, "meds_master") * 0.05f + GetSkill(uid, "health_master") * 0.05f;

                int blockChance = GetSkill(uid, "thorns") * 5 + GetSkill(uid, "thorns_master") * 5;
                if (blockChance > 0 && UnityEngine.Random.Range(0, 100) < blockChance)
                {
                    info.damageTypes.ScaleAll(0f);
                    return;
                }
                if (GetSkill(uid, "thorns_retaliate") > 0)
                    victim.Heal(GetSkill(uid, "thorns_retaliate") * 1.5f);
                if (victim.GetMounted() != null)
                {
                    reduction += GetSkill(uid, "veh_armor") * 0.06f + GetSkill(uid, "veh_plating") * 0.07f
                        + GetSkill(uid, "veh_guard") * 0.07f + GetSkill(uid, "veh_passenger") * 0.05f + GetSkill(uid, "veh_crew") * 0.05f
                        + GetSkill(uid, "veh_escort") * 0.05f + GetSkill(uid, "veh_convoy") * 0.05f
                        + GetSkill(uid, "veh_handling") * 0.04f + GetSkill(uid, "veh_master_2") * 0.04f;
                }
                info.damageTypes.ScaleAll(1f - Mathf.Clamp(reduction, 0f, 0.65f));
            }

            BaseVehicle vehicle = entity as BaseVehicle;
            if (vehicle != null)
            {
                float bestReduction = 0f;
                foreach (var point in vehicle.allMountPoints)
                {
                    if (point == null || point.mountable == null) continue;
                    BasePlayer occupant = point.mountable.GetMounted() as BasePlayer;
                    if (occupant == null || !occupant.userID.IsSteamId()) continue;
                    ulong uid = occupant.userID;
                    float reduction = GetSkill(uid, "veh_mechanic") * 0.06f
                        + GetSkill(uid, "veh_repair") * 0.04f + GetSkill(uid, "veh_master") * 0.05f
                        + GetSkill(uid, "veh_control") * 0.04f + GetSkill(uid, "veh_fortress") * 0.06f
                        + GetSkill(uid, "veh_master_2") * 0.03f;
                    if (npcAttack)
                        reduction += GetSkill(uid, "veh_plating") * 0.03f
                            + GetSkill(uid, "veh_guard") * 0.04f + GetSkill(uid, "veh_escort") * 0.03f;
                    bestReduction = Mathf.Max(bestReduction, reduction);
                }
                if (bestReduction > 0f)
                    info.damageTypes.ScaleAll(1f - Mathf.Clamp(bestReduction, 0f, 0.45f));
            }

            if (victim != null && victim.userID.IsSteamId() &&
                info.damageTypes.Get(Rust.DamageType.Radiation) > 0f && victim.metabolism != null)
            {
                int radRank = GetSkill(victim.userID, "rad") + GetSkill(victim.userID, "rad_filter")
                    + GetSkill(victim.userID, "rad_master") + GetSkill(victim.userID, "rad_filter_2")
                    + GetSkill(victim.userID, "rad_master_2");
                if (radRank > 0)
                {
                    victim.metabolism.radiation_poison.value = Mathf.Max(
                        0f, victim.metabolism.radiation_poison.value - radRank * 0.12f);
                }
            }
        }

        private void OnWeaponFired(BaseProjectile projectile, BasePlayer player, ItemModProjectile component, ProtoBuf.ProjectileShoot projectiles)
        {
            if (projectile == null || player == null || !player.userID.IsSteamId()) return;

            int ammoRank = GetSkill(player.userID, "ammo");
            int ammoSpecialistRank = GetSkill(player.userID, "ammo_saver") +
                GetSkill(player.userID, "ammo_precision") + GetSkill(player.userID, "ammo_master");
            float saveChance = Mathf.Min(70f, ammoRank * 15f + ammoSpecialistRank * 3f);
            if (saveChance <= 0f || UnityEngine.Random.Range(0f, 100f) >= saveChance) return;

            // This hook runs before the shot is processed. Refund one round on the next tick.
            timer.Once(0f, () =>
            {
                if (projectile == null || projectile.IsDestroyed || projectile.primaryMagazine == null) return;
                var magazine = projectile.primaryMagazine;
                if (magazine.contents < magazine.capacity)
                {
                    magazine.contents++;
                    projectile.SendNetworkUpdateImmediate();
                }
            });
        }

        private object OnHealingItemUse(MedicalTool tool, BasePlayer fromPlayer, IMedicalToolTarget target)
        {
            if (fromPlayer == null || target == null || !fromPlayer.userID.IsSteamId()) return null;
            BasePlayer healedPlayer = target.GetEntity() as BasePlayer;
            if (healedPlayer == null) return null;
            ulong uid = fromPlayer.userID;
            float bonusHeal = GetSkill(uid, "meds") * 2f
                + GetSkill(uid, "meds_surgeon") * 2f + GetSkill(uid, "meds_trauma") * 2f
                + GetSkill(uid, "medical_syringe") * 2f + GetSkill(uid, "medical_doctor") * 2f
                + GetSkill(uid, "health_recovery") * 2f;
            if (healedPlayer != fromPlayer)
                bonusHeal += GetSkill(uid, "med_triage") * 2f + GetSkill(uid, "medical_surgeon") * 2f;
            if (healedPlayer.health < 40f)
                bonusHeal += GetSkill(uid, "med_emergency") * 2f + GetSkill(uid, "health_master") * 2f
                    + GetSkill(uid, "meds_master") * 2f + GetSkill(uid, "medical_master") * 2f;
            if (bonusHeal > 0f)
            {
                timer.Once(0.1f, () =>
                {
                    if (healedPlayer != null && !healedPlayer.IsDestroyed && !healedPlayer.IsDead())
                        healedPlayer.Heal(Mathf.Min(28f, bonusHeal));
                });
            }
            return null;
        }

        private object OnItemCraft(ItemCraftTask task, BasePlayer player, Item fromTempBlueprint)
        {
            if (task == null || player == null || !player.userID.IsSteamId()) return null;
            ItemDefinition target = task.blueprint == null ? null : task.blueprint.targetItem;
            string name = target == null ? "" : target.shortname;
            ulong uid = player.userID;
            float reduction = GetSkill(uid, "eng_crafter") * 0.07f
                + GetSkill(uid, "eng_quickhands") * 0.04f + GetSkill(uid, "eng_efficiency") * 0.04f
                + GetSkill(uid, "eng_master") * 0.03f + GetSkill(uid, "eng_master_3") * 0.04f;
            if (name.StartsWith("wall.") || name.StartsWith("floor.") || name.StartsWith("foundation.") ||
                name.StartsWith("door.") || name.Contains("building"))
                reduction += GetSkill(uid, "eng_builder") * 0.06f + GetSkill(uid, "eng_architect") * 0.06f
                    + GetSkill(uid, "eng_fortress") * 0.06f;
            if (name.StartsWith("rifle.") || name.StartsWith("smg.") || name.StartsWith("pistol.") ||
                name.StartsWith("shotgun.") || name.StartsWith("ammo."))
                reduction += GetSkill(uid, "eng_weapon") * 0.06f;
            if (name.Contains("metal") || name.Contains("pipe") || name.Contains("spring") ||
                name.Contains("gear") || name.Contains("sheet"))
                reduction += GetSkill(uid, "eng_smith") * 0.05f + GetSkill(uid, "eng_industry") * 0.05f
                    + GetSkill(uid, "eng_engineer") * 0.04f;
            if (name.Contains("syringe") || name.Contains("medical") || name.Contains("bandage") ||
                name.Contains("largemedkit") || name.Contains("antirad"))
                reduction += GetSkill(uid, "eng_precision") * 0.06f;
            if (name.Contains("metal.plate") || name.StartsWith("roadsign.") ||
                name == "coffeecan.helmet" || name.StartsWith("heavy.plate.") ||
                name == "hazmatsuit")
                reduction += GetSkill(uid, "eng_reinforce") * 0.06f;
            if (reduction > 0f) TryReduceCraftTime(task, Mathf.Clamp(reduction, 0f, 0.55f));
            return null;
        }

        private void TryReduceCraftTime(ItemCraftTask task, float reduction)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            System.Type type = typeof(ItemCraftTask);
            FieldInfo field = type.GetField("endTime", flags) ?? type.GetField("EndTime", flags);

            if (field != null && field.FieldType == typeof(float) && !field.IsInitOnly)
            {
                float endTime = (float)field.GetValue(task);
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (endTime > now)
                    field.SetValue(task, now + (endTime - now) * (1f - reduction));
                return;
            }

            PropertyInfo property = type.GetProperty("endTime", flags) ?? type.GetProperty("EndTime", flags);
            if (property != null && property.CanRead && property.CanWrite && property.PropertyType == typeof(float))
            {
                float endTime = (float)property.GetValue(task, null);
                float now = UnityEngine.Time.realtimeSinceStartup;
                if (endTime > now)
                    property.SetValue(task, now + (endTime - now) * (1f - reduction), null);
            }
        }

        private void OnItemCraftFinished(ItemCraftTask task, Item item, ItemCrafter crafter)
        {
            BasePlayer player = crafter == null ? null : crafter.owner;
            if (player == null || item == null || item.info == null) return;
            ulong uid = player.userID;
            string craftedName = item.info.shortname ?? "";
            bool logisticsItem = craftedName.StartsWith("box.") || craftedName == "locker" ||
                craftedName == "stash.small" || craftedName == "gears" || craftedName == "metalpipe" ||
                craftedName == "metalspring" || craftedName == "sheetmetal" || craftedName == "sewingkit" ||
                craftedName == "metalblade" || craftedName == "rope";
            float xp = Mathf.Max(1, item.amount) * 2f + GetSkill(uid, "eng_recycler") * 2f
                + GetSkill(uid, "eng_research") * 3f + (logisticsItem ? GetSkill(uid, "eng_logistics") * 2f : 0f)
                + GetSkill(uid, "eng_master") * 3f;
            AddXp(player, xp, "craft");

            if (GetSkill(uid, "eng_salvage") > 0 &&
                UnityEngine.Random.Range(0f, 1f) < 0.12f * GetSkill(uid, "eng_salvage"))
                GiveSkillItem(player, "metal.fragments", UnityEngine.Random.Range(4, 13));
            if (GetSkill(uid, "eng_master_2") > 0 &&
                UnityEngine.Random.Range(0f, 1f) < 0.08f * GetSkill(uid, "eng_master_2"))
            {
                string[] components = { "gears", "metalpipe", "metalspring", "sewingkit", "sheetmetal" };
                GiveSkillItem(player, components[UnityEngine.Random.Range(0, components.Length)], 1);
            }
            if (GetSkill(uid, "eng_artisan") > 0 && item.info.stackable > 1 &&
                item.amount < item.info.stackable &&
                UnityEngine.Random.Range(0f, 1f) < 0.08f * GetSkill(uid, "eng_artisan"))
            {
                Item extra = ItemManager.CreateByItemID(item.info.itemid, 1, item.skin);
                if (extra != null) player.GiveItem(extra);
            }
        }

        private void OnEntityMounted(BaseMountable mountable, BasePlayer player)
        {
            if (mountable == null || player == null || !player.userID.IsSteamId()) return;
            BaseVehicle vehicle = mountable.GetComponentInParent<BaseVehicle>();
            if (vehicle == null) return;
            ulong uid = player.userID;
            bool driverSeat = false;
            foreach (var point in vehicle.allMountPoints)
            {
                if (point != null && point.mountable == mountable && point.isDriver)
                {
                    driverSeat = true;
                    break;
                }
            }

            float xp = GetSkill(uid, "veh_engine") * 2f + GetSkill(uid, "veh_explorer") * 2f;
            if (driverSeat)
                xp += GetSkill(uid, "veh_driver") * 8f + GetSkill(uid, "veh_racer") * 5f
                    + GetSkill(uid, "veh_route") * 4f;
            if (xp > 0f)
            {
                float now = UnityEngine.Time.realtimeSinceStartup;
                float last;
                if (!_mountXpCooldown.TryGetValue(uid, out last) || now - last >= 120f)
                {
                    _mountXpCooldown[uid] = now;
                    AddXp(player, xp, "vehicle");
                }
            }
            int repairRank = GetSkill(uid, "veh_repair");
            if (repairRank > 0) vehicle.Heal(repairRank * 8f);
        }
    }
}