using System;
using System.Collections.Generic;
using System.Drawing;

namespace CatFishGame
{
    /// <summary>
    /// Статическая платформа — на ней стоит котик.
    /// </summary>
    public class Platform
    {
        public Rectangle Bounds;

        public Platform(int x, int y, int w, int h)
        {
            Bounds = new Rectangle(x, y, w, h);
        }
    }

    /// <summary>
    /// Движущаяся платформа — перемещается по горизонтали или вертикали.
    /// </summary>
    public class MovingPlatform
    {
        public Rectangle Bounds;
        public int Range;
        public bool Horizontal;
        public int Speed;
        public int StartPos;
        public int Direction = 1;

        public MovingPlatform(int x, int y, int w, int h, int range, bool horizontal, int speed)
        {
            Bounds = new Rectangle(x, y, w, h);
            Range = range;
            Horizontal = horizontal;
            Speed = speed;
            StartPos = horizontal ? x : y;
        }

        public void Update()
        {
            if (Horizontal)
            {
                Bounds.X += Speed * Direction;
                if (Bounds.X > StartPos + Range) { Bounds.X = StartPos + Range; Direction = -1; }
                if (Bounds.X < StartPos) { Bounds.X = StartPos; Direction = 1; }
            }
            else
            {
                Bounds.Y += Speed * Direction;
                if (Bounds.Y > StartPos + Range) { Bounds.Y = StartPos + Range; Direction = -1; }
                if (Bounds.Y < StartPos) { Bounds.Y = StartPos; Direction = 1; }
            }
        }
    }

    /// <summary>
    /// Рыбка — коллекционный предмет. Анимированно покачивается вверх-вниз.
    /// </summary>
    public class Fish
    {
        public Point Position;
        public bool Collected;
        private int phase;

        public Fish(int x, int y)
        {
            Position = new Point(x, y);
            Collected = false;
            phase = (x * 7 + y * 3) % 100; // псевдо-случайная фаза анимации
        }

        /// <summary>Смещение по вертикали для эффекта покачивания.</summary>
        public int BobOffset(int tick)
        {
            int t = (tick + phase) % 60;
            double rad = (t / 60.0) * 2.0 * Math.PI;
            return (int)(Math.Sin(rad) * 4.0);
        }

        /// <summary>Прямоугольник для проверки столкновения (с учётом покачивания).</summary>
        public Rectangle HitBox(int tick)
        {
            int s = 26;
            int yo = BobOffset(tick);
            return new Rectangle(Position.X, Position.Y + yo, s, s);
        }
    }

    /// <summary>
    /// Шипы — опасные препятствия. При касании игра заканчивается.
    /// </summary>
    public class Spike
    {
        public Rectangle Bounds;

        public Spike(int x, int y, int w, int h)
        {
            Bounds = new Rectangle(x, y, w, h);
        }
    }

    /// <summary>
    /// Враг-собака — перемещается по горизонтали. Котик должен её обходить.
    /// </summary>
    public class Enemy
    {
        public Rectangle Bounds;
        public int StartX;
        public int Range;
        public int Speed;
        public int Direction = 1;

        public Enemy(int x, int y, int w, int h, int range, int speed)
        {
            Bounds = new Rectangle(x, y, w, h);
            StartX = x;
            Range = range;
            Speed = speed;
        }

        public void Update()
        {
            Bounds.X += Speed * Direction;
            if (Bounds.X > StartX + Range) { Bounds.X = StartX + Range; Direction = -1; }
            if (Bounds.X < StartX) { Bounds.X = StartX; Direction = 1; }
        }
    }

    /// <summary>
    /// Уровень игры. Содержит все объекты сцены, точку старта котика,
    /// позицию выхода и лимит времени (в секундах).
    /// </summary>
    public class Level
    {
        public List<Platform> Platforms = new List<Platform>();
        public List<MovingPlatform> MovingPlatforms = new List<MovingPlatform>();
        public List<Fish> Fishes = new List<Fish>();
        public List<Spike> Spikes = new List<Spike>();
        public List<Enemy> Enemies = new List<Enemy>();
        // Пол уровня — отдельные прямоугольники, которые рисуются
        // собственной текстурой (floor_<level>.png) и участвуют в коллизиях
        // наравне с обычными платформами. Хранится отдельно, чтобы текстура
        // пола не совпадала с текстурой приподнятых платформ.
        public List<Rectangle> Floor = new List<Rectangle>();
        public Rectangle ExitDoor;
        public Rectangle Lava;
        public Point StartPosition;
        public int TimeLimit;       // в секундах
        public string Name;
        public string Subtitle;
        public int LevelNumber;

        public int TotalFish { get { return Fishes.Count; } }

        /// <summary>Сколько рыбок уже собрано на уровне.</summary>
        public int CollectedFishCount()
        {
            int n = 0;
            foreach (var f in Fishes) if (f.Collected) n++;
            return n;
        }
    }

    /// <summary>
    /// Фабрика уровней. Создаёт три уровня с нарастающей сложностью:
    ///  1) Простые платформы во дворе.
    ///  2) Движущиеся платформы над лавой.
    ///  3) Лес с врагами-собаками.
    /// </summary>
    public static class LevelFactory
    {
        // Размер игрового поля (в пикселях) — общий для всех уровней.
        public const int WorldWidth = 900;
        public const int WorldHeight = 600;
        public const int GroundY = 560;

        public static List<Level> CreateAll()
        {
            var list = new List<Level>();
            list.Add(CreateLevel1());
            list.Add(CreateLevel2());
            list.Add(CreateLevel3());
            return list;
        }

        // ---------- Уровень 1: Дворик ----------
        // Простые статические платформы, узкие площадки для точных прыжков.
        private static Level CreateLevel1()
        {
            var lvl = new Level();
            lvl.LevelNumber = 1;
            lvl.Name = "Дворик";
            lvl.Subtitle = "Точные прыжки над шипами";
            lvl.TimeLimit = 40;
            lvl.StartPosition = new Point(60, 500);

            // Земля (пол) — отдельная текстура floor_1.png
            lvl.Floor.Add(new Rectangle(0, GroundY, WorldWidth, 40));

            // Несколько приподнятых платформ
            lvl.Platforms.Add(new Platform(180, 470, 85, 20));
            lvl.Platforms.Add(new Platform(360, 390, 85, 20));
            lvl.Platforms.Add(new Platform(550, 470, 85, 20));
            lvl.Platforms.Add(new Platform(720, 360, 85, 20));

            // Шипы под промежутками между площадками.
            lvl.Spikes.Add(new Spike(300, 540, 50, 20));
            lvl.Spikes.Add(new Spike(480, 540, 50, 20));
            lvl.Spikes.Add(new Spike(650, 540, 50, 20));

            // Три рыбки наверху и одна на земле между первыми двумя участками шипов.
            lvl.Fishes.Add(new Fish(220, 435));
            lvl.Fishes.Add(new Fish(400, 355));
            lvl.Fishes.Add(new Fish(760, 325));
            lvl.Fishes.Add(new Fish(410, 525));

            // Выход — справа на земле
            lvl.ExitDoor = new Rectangle(840, 480, 40, 80);

            return lvl;
        }

        // ---------- Уровень 2: Лавовый ручей ----------
        private static Level CreateLevel2()
        {
            var lvl = new Level {
                LevelNumber = 2, Name = "Лавовый ручей",
                Subtitle = "Прыгай по платформам — внизу лава!",
                TimeLimit = 50, StartPosition = new Point(60, 480),
                Lava = new Rectangle(0, 550, WorldWidth, 50),
                ExitDoor = new Rectangle(850, 440, 40, 80)
            };
            // Берега лавы — это пол уровня 2 (каменная текстура floor_2.png).
            // Хранятся в Floor, чтобы рисоваться отдельной текстурой.
            lvl.Floor.Add(new Rectangle(0, 520, 140, 80));
            lvl.Floor.Add(new Rectangle(760, 520, 140, 80));
            lvl.Platforms.Add(new Platform(390, 430, 90, 20));
            // Узкие движущиеся площадки требуют выбирать момент прыжка.
            lvl.MovingPlatforms.Add(new MovingPlatform(200, 470, 90, 20, 40, true, 2));
            lvl.MovingPlatforms.Add(new MovingPlatform(580, 430, 90, 20, 70, false, 2));
            lvl.Fishes.Add(new Fish(250, 435));
            lvl.Fishes.Add(new Fish(410, 395));
            lvl.Fishes.Add(new Fish(630, 435));
            lvl.Fishes.Add(new Fish(840, 485));
            return lvl;
        }

        // ---------- Уровень 3: Лес ----------
        private static Level CreateLevel3()
        {
            var lvl = new Level {
                LevelNumber = 3, Name = "Лес",
                Subtitle = "Рыбки на площадках и внизу — берегись собак",
                TimeLimit = 55, StartPosition = new Point(60, 520),
                ExitDoor = new Rectangle(850, 320, 40, 80)
            };
            // Земля (пол) — отдельная текстура floor_3.png
            lvl.Floor.Add(new Rectangle(0, GroundY, WorldWidth, 40));
            // Промежутки 110 px и подъёмы 70 px: прыгать нужно ближе к краю.
            lvl.Platforms.Add(new Platform(150, 470, 90, 20));
            lvl.Platforms.Add(new Platform(350, 400, 90, 20));
            lvl.Platforms.Add(new Platform(550, 470, 90, 20));
            lvl.Platforms.Add(new Platform(750, 400, 110, 30));
            lvl.Enemies.Add(new Enemy(350, 522, 38, 38, 170, 3));
            lvl.Enemies.Add(new Enemy(560, 522, 38, 38, 100, 3));
            // Первая собака проходит через нижнюю рыбку: нужно дождаться безопасного момента.
            lvl.Fishes.Add(new Fish(510, 525));
            // Остальные рыбки расположены на верхнем маршруте до двери.
            lvl.Fishes.Add(new Fish(180, 435));
            lvl.Fishes.Add(new Fish(380, 365));
            lvl.Fishes.Add(new Fish(580, 435));
            lvl.Fishes.Add(new Fish(770, 365));
            lvl.Fishes.Add(new Fish(830, 365));
            return lvl;
        }
    }
}