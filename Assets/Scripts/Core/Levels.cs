// AUTO-GENERATED level pack (source: tools/build_levels.py). Edit with care.
using System;
using System.Collections.Generic;

namespace Swompi.Core
{
    public static class Levels
    {
        static List<LevelDef> cache;

        public static List<LevelDef> All()
        {
            if (cache == null) Build();
            return cache;
        }

        public static int Count { get { return All().Count; } }

        public static LevelDef Get(int index)
        {
            var all = All();
            if (all.Count == 0) return null;
            if (index < 0) index = 0;
            if (index >= all.Count) index = all.Count - 1;
            return all[index];
        }

        static void Add(List<LevelDef> list, string id, string name, string hint, float need, float startWater, float par, float budget, float poison, string body)
        {
            list.Add(LevelParser.Parse(id, name, hint, body, need, startWater, par, budget, poison));
        }

        static void Build()
        {
            cache = new List<LevelDef>();
            Add(cache, "level_01", "Первые капли", "Зажми левую кнопку мыши и проведи по земле — вода сама найдёт дорогу к ванной.", 20f, 0f, 45f, 30f, 0f,
                "######################\n#S....               #\n#.....               #\n#.....               #\n#                    #\n#                    #\n#                    #\n#                    #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_02", "Ступеньки", "Напои уточек водой — они принесут звезду. Потом доберись до ванной.", 20f, 0f, 60f, 36f, 0f,
                "######################\n#S....               #\n#.....               #\n#.....               #\n#                    #\n#        .*.         #\n#                    #\n#              *.    #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_03", "Ядовитое озеро", "Озеро из яда перекрыло левую половину. Спусти его в решётку, а потом веди воду к ванной!", 20f, 0f, 100f, 38f, 0f,
                "######################\n#S....               #\n#.....      O        #\n#.....O              #\n#         #          #\n#ppppppppp#          #\n#         #          #\n# D                  #\n#            ####B####\n#  O         #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_04", "Клад", "Сокровища спрятаны в земле. Раскопай их все — за каждое дают звезду!", 20f, 0f, 75f, 34f, 0f,
                "######################\n#S....               #\n#.....               #\n#.....  O            #\n#                    #\n#              .*    #\n#           O        #\n#                    #\n#            ####B####\n#     O      #bbbbbbb#\n#         O  #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_05", "Замок", "Вода нажмёт на кнопку — и ворота перед ванной откроются.", 20f, 0f, 80f, 38f, 0f,
                "######################\n#S....               #\n#.....  ...          #\n#.....  /..          #\n#                    #\n#                    #\n#                    #\n#                G   #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_06", "Хитрые блоки", "Жёлтые блоки не прокопать. Напои кнопку водой — блоки исчезнут и откроют спуск.", 22f, 0f, 100f, 58f, 0f,
                "######################\n#S....               #\n#.....         ..    #\n#.....         /.    #\n#                    #\n##########tt##########\n#                    #\n#           *.       #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_07", "Водоворот", "В решётку вода утекает навсегда! Открывай бассейн там, где нет решётки — справа.", 25f, 0f, 100f, 20f, 0f,
                "######################\n#S..                 #\n#...    O.           #\n#...                 #\n#    wwwwwwww        #\n#                    #\n#     D              #\n#              *     #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_08", "Ядовитый дождь", "Ядовитая камера висит прямо над ванной! Сначала спусти яд в решётку справа, потом копай к ванной.", 20f, 0f, 120f, 34f, 14f,
                "######################\n#S...                #\n#....                #\n#....                #\n#                    #\n#              ..P.. #\n#              ..... #\n#        *          D#\n#            ####B####\n#    O       #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_09", "Уточкин водопад", "Три уточки ждут воды на разных уровнях. Проведи ручеёк через все пещерки!", 22f, 0f, 110f, 38f, 0f,
                "######################\n#S...                #\n#....                #\n#....                #\n#     ...            #\n#     .*.            #\n#         ...        #\n#  O      .*.  *     #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_10", "Два ключа", "Кнопка, блоки, ворота, яд и уточки — всё в одном месте. Думай наперёд!", 24f, 0f, 130f, 64f, 0f,
                "######################\n#S...                #\n#.... ...            #\n#.... /.*       pppp #\n#                    #\n##########tt#        #\n#                    #\n#            *   G D #\n#            ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_11", "Трубы", "Вода сама побежит по трубам, но ворота закрыты. Нажми кнопку в нижней комнате и открой выход к ванной!", 24f, 0f, 140f, 76f, 0f,
                "######################\n#S...                #\n#.......G...*.....   #\n#....                #\n#           ppp  *   #\n#                    #\n#                .   #\n# ...                #\n# /..        ####B####\n#            #bbbbbbb#\n#            #bbbbbbb#\n#            #bbbbbbb#\n######################");
            Add(cache, "level_12", "Финал", "Последнее испытание для настоящего сантехника: яд, кнопка, ворота и три звезды!", 26f, 0f, 170f, 72f, 0f,
                "######################\n#S...                #\n#.... O              #\n#....                #\n#       ppppp D      #\n#                    #\n#         *          #\n#                G   #\n#            ####B####\n#            #bbbbbbb#\n#        O   #bbbbbbb#\n# /.         #bbbbbbb#\n######################");
        }
    }
}
