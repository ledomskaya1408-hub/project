using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatFishGame
{
    /// <summary>
    /// Главная форма игры. Реализует игровой цикл, физику котика,
    /// коллизии с платформами, сбор рыбок, шипы, врагов, таймер и
    /// переход между уровнями. После третьего уровня (или проигрыша)
    /// открывает форму итогов.
    /// </summary>
    public class GameForm : Form
    {
        // ---------- Игровое поле ----------
        private const int FieldWidth = LevelFactory.WorldWidth;
        private const int FieldHeight = LevelFactory.WorldHeight;
        private const int HudHeight = 60; // верхняя полоса HUD

        // ---------- Таймеры ----------
        private Timer frameTimer;     // цикл отрисовки/физики (~60 fps)
        private Timer secondTimer;    // ежесекундный таймер (для HUD)

        // ---------- Состояние ----------
        private List<Level> levels;
        private int levelIndex = 0;
        private Level CurrentLevel { get { return levels[levelIndex]; } }

        // Игрок
        private float px, py;         // позиция котика
        private float vx, vy;         // скорость
        private bool onGround = false;
        private bool facingRight = true;
        private const float Gravity = 0.6f;
        private const float MoveSpeed = 4.2f;
        private const float JumpVel = -12.5f;
        private const float MaxFall = 16f;
        private const int PlayerW = 36;
        private const int PlayerH = 40;

        // Состояние ввода
        private bool keyLeft, keyRight, keyJump;
        private readonly HashSet<Keys> pressedKeys = new HashSet<Keys>();
        private bool resultsOpened;

        // Состояние игры
        private int tick = 0;
        private int timeRemaining;    // в секундах
        private int totalFishAll = 0; // всего собрано рыбок за все уровни
        private int totalTimeUsed = 0;// суммарно потрачено секунд
        private bool paused = false;
        private string flashMessage = "";   // краткое сообщение поверх экрана
        private int flashTimer = 0;          // сколько кадров показывать

        // Звук шагов. Играет только на уровнях 1 (трава) и 3 (бетон), когда
        // котик идёт по земле. Интервал — кадры между шагами (~300 мс при 60 fps).
        private const int FootstepInterval = 18;
        private int footstepTimer = 0;

        //sound_changes
        // Звук лая собаки. Играет только на уровне 3 (Лес), где есть враги-собаки.
        // Интервал — кадры между лаями (~2.5 сек при 60 fps), чтобы звук был
        // атмосферным фоном, а не сплошным гавканьем.
        private const int DogBarkInterval = 150;
        private int dogBarkTimer = 0;


        //main
        // Звук открывания двери. Играет ОДИН раз — в тот момент, когда собрана
        // последняя рыбка и дверь впервые становится «готовой». Без этого флага
        // звук повторялся бы каждый кадр, пока дверь открыта.
        private bool doorOpenSoundPlayed = false;

        // Фаза перехода
        private enum Phase { Playing, LevelDone, GameOver, AllDone }
        private Phase phase = Phase.Playing;
        private int phaseTimer = 0;

        public GameForm()
        {
            this.Text = "Котик и Рыбки";
            this.ClientSize = new Size(FieldWidth, FieldHeight + HudHeight);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackColor = Color.FromArgb(120, 200, 240);
            this.DoubleBuffered = true;
            this.KeyPreview = true;

            levels = LevelFactory.CreateAll();
            LoadLevel(0);

            // Игровой таймер (~60 fps)
            frameTimer = new Timer();
            frameTimer.Interval = 16;
            frameTimer.Tick += FrameTimer_Tick;
            frameTimer.Start();

            // Секундный таймер — тикает только в фазе Playing
            secondTimer = new Timer();
            secondTimer.Interval = 1000;
            secondTimer.Tick += SecondTimer_Tick;
            secondTimer.Start();
        }

        // ---------- Загрузка уровня ----------
        private void LoadLevel(int idx)
        {
            ClearInput();
            levelIndex = idx;
            var lvl = CurrentLevel;
            px = lvl.StartPosition.X;
            py = lvl.StartPosition.Y;
            vx = vy = 0;
            onGround = false;
            facingRight = true;
            timeRemaining = lvl.TimeLimit;
            phase = Phase.Playing;
            phaseTimer = 0;
            footstepTimer = 0;            // сбрасываем звук шагов
            //sound_changes
            dogBarkTimer = 0;             // сбрасываем таймер лая собаки

            //main
            doorOpenSoundPlayed = false;  // дверь ещё не открыта — звук сможет сыграть
            if (secondTimer != null) { secondTimer.Stop(); secondTimer.Start(); }
            ShowFlash("Уровень " + lvl.LevelNumber + ": " + lvl.Name, 90);
            this.Invalidate();
        }

        // ---------- Ввод ----------
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            e.Handled = true;
            e.SuppressKeyPress = true;
            if (!pressedKeys.Add(e.KeyCode)) return;
            if (phase != Phase.Playing && e.KeyCode != Keys.Escape) return;
            switch (e.KeyCode)
            {
                case Keys.Left:  keyLeft = true; facingRight = false; break;
                case Keys.Right: keyRight = true; facingRight = true; break;
                case Keys.Up:
                case Keys.Space: keyJump = true; break;
                case Keys.P: paused = !paused; ClearMovement(); break;
                case Keys.Escape:
                    if (phase != Phase.Playing || paused)
                    {
                        ReturnToMenu();
                    }
                    else
                    {
                        paused = true;
                        ClearMovement();
                    }
                    break;
            }
            e.Handled = true;
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            pressedKeys.Remove(e.KeyCode);
            switch (e.KeyCode)
            {
                case Keys.Left:  keyLeft = false; break;
                case Keys.Right: keyRight = false; break;
                case Keys.Up:
                case Keys.Space: keyJump = pressedKeys.Contains(Keys.Up) || pressedKeys.Contains(Keys.Space); break;
            }
            e.Handled = true;
        }

        private void ClearMovement()
        {
            keyLeft = keyRight = keyJump = false;
        }

        private void ClearInput()
        {
            pressedKeys.Clear();
            ClearMovement();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            ClearInput();
            if (phase == Phase.Playing && !resultsOpened)
            {
                paused = true;
                Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                frameTimer?.Dispose();
                secondTimer?.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------- Игровой цикл ----------
        private void FrameTimer_Tick(object sender, EventArgs e)
        {
            if (resultsOpened || IsDisposed) return;
            if (paused) { this.Invalidate(); return; }
            tick++;
            if (flashTimer > 0) flashTimer--;

            if (phase == Phase.Playing)
            {
                UpdatePhysics();
                if (phase != Phase.Playing) return;
                UpdateFootsteps();
                //sound_changes
                UpdateDogBark();

                //main
                UpdateLevelEntities();
                CheckHazards();
                if (phase != Phase.Playing) return;
                CheckFishCollection();
                CheckExitReached();
            }
            else if (phase == Phase.LevelDone)
            {
                phaseTimer--;
                if (phaseTimer <= 0)
                {
                    if (levelIndex + 1 < levels.Count)
                    {
                        LoadLevel(levelIndex + 1);
                    }
                    else
                    {
                        phase = Phase.AllDone;
                        phaseTimer = 60;
                    }
                }
            }
            else if (phase == Phase.AllDone)
            {
                phaseTimer--;
                if (phaseTimer <= 0)
                {
                    OpenResults(victory: true);
                    return;
                }
            }

            this.Invalidate();
        }

        private void SecondTimer_Tick(object sender, EventArgs e)
        {
            if (paused || resultsOpened || IsDisposed) return;
            if (phase != Phase.Playing) return;
            timeRemaining--;
            totalTimeUsed++;
            if (timeRemaining <= 0)
            {
                timeRemaining = 0;
                LoseGame("Время вышло.");
            }
        }

        // ---------- Звуки шагов ----------

        /// <summary>
        /// Проигрывает звук шага, когда котик идёт по земле.
        ///  - Уровень 1 (Дворик): звук травы — footstep_grass.
        ///  - Уровень 2 (Лавовый ручей): звук бетона — footstep_concrete
        ///    (котик ходит по каменным берегам).
        ///  - Уровень 3 (Лес): звук бетона — footstep_concrete.
        /// Звук играется с интервалом FootstepInterval кадров, чтобы получить
        /// ритм «шаг-шаг-шаг», а не сплошной гул.
        /// </summary>
        private void UpdateFootsteps()
        {
            int lvl = CurrentLevel.LevelNumber;

            // Выбираем звук шага по уровню.
            string soundName;
            if (lvl == 1) soundName = "footstep_grass";
            else if (lvl == 2 || lvl == 3) soundName = "footstep_concrete";
            else return;  // на всякий случай — для неизвестных уровней тишина

            // Шаги только когда котик на земле и действительно двигается
            // (зажата стрелка влево/вправо). Стоит на месте — тишина.
            bool moving = (keyLeft || keyRight) && onGround && !paused;
            if (!moving)
            {
                // Сбрасываем таймер, чтобы первый шаг после остановки/прыжка
                // прозвучал сразу.
                footstepTimer = 0;
                return;
            }

            // Если котик только начал идти — играем шаг сразу.
            if (footstepTimer <= 0)
            {
                SoundManager.Play(soundName);
                footstepTimer = FootstepInterval;
            }
            else
            {
                footstepTimer--;
            }
        }

        //sound_changes
        // ---------- Лай собаки ----------

        /// <summary>
        /// Проигрывает лай собаки с интервалом DogBarkInterval кадров
        /// (~2.5 сек при 60 fps) — только на уровне 3 (Лес), где есть враги.
        /// На уровнях 1 и 2 собак нет, поэтому тишина.
        /// Звук играет фоном, создаёт атмосферу угрозы, пока котик идёт к двери.
        /// </summary>
        private void UpdateDogBark()
        {
            // Лай звучит только на уровне 3.
            if (CurrentLevel.LevelNumber != 3) return;
            // На паузе — не лаем.
            if (paused) return;
            // Если собак на уровне не осталось (мало ли) — тоже не лаем.
            if (CurrentLevel.Enemies.Count == 0) return;

            if (dogBarkTimer <= 0)
            {
                SoundManager.Play("dog_bark");
                dogBarkTimer = DogBarkInterval;
            }
            else
            {
                dogBarkTimer--;
            }
        }


         //main
        // ---------- Физика и движение ----------

        private void UpdatePhysics()
        {
            // 1) Запоминаем платформу, на которой котик стоит прямо сейчас,
            //    чтобы потом «перевезти» его при движении этой платформы.
            MovingPlatform standingOn = null;
            if (onGround)
            {
                var pr0 = PlayerRect;
                Rectangle feet = new Rectangle(pr0.X + 2, pr0.Bottom, pr0.Width - 4, 3);
                foreach (var mp in CurrentLevel.MovingPlatforms)
                {
                    if (feet.IntersectsWith(mp.Bounds)) { standingOn = mp; break; }
                }
            }

            // 2) Обновляем все движущиеся платформы и применяем смещение
            //    к котику, если он стоит на такой платформе.
            foreach (var mp in CurrentLevel.MovingPlatforms)
            {
                int oldX = mp.Bounds.X;
                int oldY = mp.Bounds.Y;
                mp.Update();
                if (mp != standingOn && vy >= 0 &&
                    px + PlayerW > mp.Bounds.Left && px < mp.Bounds.Right &&
                    py + PlayerH <= oldY && py + PlayerH >= mp.Bounds.Top)
                {
                    py = mp.Bounds.Top - PlayerH;
                    vy = 0;
                    onGround = true;
                }
                if (mp == standingOn)
                {
                    px += mp.Bounds.X - oldX;
                    py += mp.Bounds.Y - oldY;
                }
            }

            // 3) Горизонтальный ввод
            if (keyLeft && !keyRight)
            {
                vx = -MoveSpeed;
                facingRight = false;
            }
            else if (keyRight && !keyLeft)
            {
                vx = MoveSpeed;
                facingRight = true;
            }
            else
            {
                vx = 0;
            }

            // 4) Прыжок
            if (keyJump && onGround)
            {
                vy = JumpVel;
                onGround = false;
            }

            // 5) Гравитация
            vy += Gravity;
            if (vy > MaxFall) vy = MaxFall;

            // 6) Горизонтальное движение + коллизии
            px += vx;
            ResolveHorizontal();

            // 7) Вертикальное движение + коллизии
            py += vy;
            onGround = false;
            ResolveVertical();

            // 8) Не выпускаем за боковые границы мира
            if (px < 0) px = 0;
            if (px + PlayerW > FieldWidth) px = FieldWidth - PlayerW;

            // 9) Падение за нижнюю границу завершает игру
            if (py > FieldHeight + 60)
            {
                LoseGame("Котик упал за пределы уровня.");
            }
        }

        private Rectangle PlayerRect
        {
            get { return new Rectangle((int)px, (int)py, PlayerW, PlayerH); }
        }

        private RectangleF PhysicsRect => new RectangleF(px, py, PlayerW, PlayerH);

        private IEnumerable<Rectangle> AllSolidRects()
        {
            // Пол участвует в коллизиях наравне с платформами
            foreach (var f in CurrentLevel.Floor) yield return f;
            foreach (var p in CurrentLevel.Platforms) yield return p.Bounds;
            foreach (var mp in CurrentLevel.MovingPlatforms) yield return mp.Bounds;
        }

        private void ResolveHorizontal()
        {
            var pr = PhysicsRect;
            foreach (var r in AllSolidRects())
            {
                if (pr.IntersectsWith(r))
                {
                    if (vx > 0) { px = r.Left - PlayerW; }
                    else if (vx < 0) { px = r.Right; }
                    vx = 0;
                    pr = PhysicsRect;
                }
            }
        }

        private void ResolveVertical()
        {
            var pr = PhysicsRect;
            foreach (var r in AllSolidRects())
            {
                if (pr.IntersectsWith(r))
                {
                    if (vy > 0)
                    {
                        py = r.Top - PlayerH;
                        vy = 0;
                        onGround = true;
                    }
                    else if (vy < 0)
                    {
                        py = r.Bottom;
                        vy = 0;
                    }
                    pr = PhysicsRect;
                }
            }
        }

        // ---------- Сущности уровня ----------

        private void UpdateLevelEntities()
        {
            // Движущиеся платформы уже обновлены в UpdatePhysics —
            // здесь только двигаем врагов.
            foreach (var en in CurrentLevel.Enemies)
            {
                en.Update();
            }
        }

        // ---------- Опасности ----------

        private void CheckHazards()
        {
            var pr = PlayerRect;
            if (!CurrentLevel.Lava.IsEmpty && pr.IntersectsWith(CurrentLevel.Lava))
            {
                LoseGame("Котик упал в лаву.");
                return;
            }
            foreach (var sp in CurrentLevel.Spikes)
            {
                if (pr.IntersectsWith(sp.Bounds))
                {
                    LoseGame("Котик попал на шипы.");
                    return;
                }
            }
            foreach (var en in CurrentLevel.Enemies)
            {
                if (pr.IntersectsWith(en.Bounds))
                {
                    LoseGame("Котик столкнулся с собакой.");
                    return;
                }
            }
        }

        private void LoseGame(string reason)
        {
            if (phase != Phase.Playing) return;
            phase = Phase.GameOver;
            // Звук проигрыша — играет при любой смерти (лава, шипы, собака,
            // падение, истечение времени).
            SoundManager.Play("game_over");
            // Останавливаем фоновую музыку — на экране результатов после
            // проигрыша должна быть тишина (звучит только джингл проигрыша).
            // Музыка возобновится, когда игрок начнёт новую игру или вернётся в меню.
            SoundManager.StopMusic();
            OpenResults(false, reason);
        }

        // ---------- Сбор рыбок ----------

        private void CheckFishCollection()
        {
            var pr = PlayerRect;
            foreach (var f in CurrentLevel.Fishes)
            {
                if (!f.Collected && pr.IntersectsWith(f.HitBox(tick)))
                {
                    f.Collected = true;
                    totalFishAll++;
                    // Звук подбора рыбки (заранее уменьшен по громкости до 50%
                    // в самом WAV-файле, т.к. SoundPlayer не умеет менять громкость).
                    SoundManager.Play("fish_collect");
                }
            }
        }

        // ---------- Выход ----------

        private void CheckExitReached()
        {
            var lvl = CurrentLevel;
            if (lvl.CollectedFishCount() < lvl.TotalFish) return;

            // Все рыбки собраны — дверь открывается. Играем звук ОДИН раз
            // за уровень (флаг doorOpenSoundPlayed сбрасывается в LoadLevel).
            if (!doorOpenSoundPlayed)
            {
                SoundManager.Play("door_open");
                doorOpenSoundPlayed = true;
            }

            var pr = PlayerRect;
            if (pr.IntersectsWith(lvl.ExitDoor))
            {
                phase = Phase.LevelDone;
                phaseTimer = 90;
                ShowFlash("Уровень пройден!", 90);
            }
        }

        // ---------- Переход к результатам ----------

        private void OpenResults(bool victory, string reason = null)
        {
            if (resultsOpened || IsDisposed) return;
            resultsOpened = true;
            ClearInput();
            frameTimer.Stop();
            secondTimer.Stop();
            var res = new ResultsForm(
                victory,
                totalFishAll,
                totalTimeUsed,
                victory ? levels.Count : levelIndex,
                levels.Count, reason);
            res.FormClosed += (s, e) =>
            {
                if (res.DialogResult == DialogResult.Retry && !IsDisposed)
                {
                    levels = LevelFactory.CreateAll();
                    totalFishAll = totalTimeUsed = tick = 0;
                    paused = resultsOpened = false;
                    LoadLevel(0);
                    Show();
                    frameTimer.Start();
                    // Возобновляем фоновую музыку — она была остановлена в LoseGame
                    // (при проигрыше) или должна продолжать играть (при победе).
                    // SoundManager.PlayMusic сам поймёт, нужно ли перезапускать:
                    // если музыка уже играет — ничего не сделает.
                    SoundManager.PlayMusic("music_background");
                }
                else if (!IsDisposed) ReturnToMenu();
            };
            res.Show();
            this.Hide();
        }

        private void ReturnToMenu()
        {
            frameTimer.Stop();
            secondTimer.Stop();
            // Возобновляем фоновую музыку для меню. Если музыка уже играет
            // (например, после победы) — ничего не произойдёт. Если была
            // остановлена при проигрыше — запустится заново.
            SoundManager.PlayMusic("music_background");
            this.Close();
        }

        // ---------- Вспомогательное ----------

        private void ShowFlash(string msg, int frames)
        {
            flashMessage = msg;
            flashTimer = frames;
        }

        // ---------- Отрисовка ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            DrawBackground(g);
            DrawLevel(g);
            DrawHUD(g);

            if (!string.IsNullOrEmpty(flashMessage) && flashTimer > 0)
            {
                DrawFlash(g);
            }

            if (paused)
            {
                DrawPauseOverlay(g);
            }
        }

        private void DrawBackground(Graphics g)
        {
            // Пробуем PNG-фон уровня (bg_level1, bg_level2, bg_level3).
            // Файл имеет размер 900×600 — рисуем в области под HUD.
            string bgName = "bg_level" + CurrentLevel.LevelNumber;
            var bgBmp = AssetManager.Get(bgName);
            if (bgBmp != null)
            {
                g.DrawImage(bgBmp, 0, HudHeight, FieldWidth, FieldHeight);
                return;
            }

            // Fallback — градиент, если PNG не найден
            Color top, bottom;
            switch (CurrentLevel.LevelNumber)
            {
                case 1: // Дворик
                    top = Color.FromArgb(135, 206, 235);
                    bottom = Color.FromArgb(190, 230, 200);
                    break;
                case 2: // Лавовый ручей в пещере
                    top = Color.FromArgb(90, 85, 110);
                    bottom = Color.FromArgb(145, 115, 110);
                    break;
                default: // Лес
                    top = Color.FromArgb(150, 205, 200);
                    bottom = Color.FromArgb(170, 205, 155);
                    break;
            }

            using (var bg = new LinearGradientBrush(
                new Rectangle(0, HudHeight, FieldWidth, FieldHeight),
                top, bottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, 0, HudHeight, FieldWidth, FieldHeight);
            }
        }

        private void DrawLevel(Graphics g)
        {
            int yOff = HudHeight;

            // Смещаем всю отрисовку уровня вниз на высоту HUD
            g.TranslateTransform(0, yOff);

            // Лава поверх фона, под безопасными берегами.
            if (!CurrentLevel.Lava.IsEmpty)
            {
                var lava = CurrentLevel.Lava;
                using (var fill = new LinearGradientBrush(lava,
                    Color.FromArgb(255, 180, 30), Color.FromArgb(190, 35, 15),
                    LinearGradientMode.Vertical))
                    g.FillRectangle(fill, lava);
                using (var glow = new Pen(Color.FromArgb(255, 235, 100), 4))
                    g.DrawLine(glow, lava.Left, lava.Top + 2, lava.Right, lava.Top + 2);
                using (var bubble = new SolidBrush(Color.FromArgb(255, 210, 65)))
                    for (int x = 15; x < lava.Right; x += 45)
                        g.FillEllipse(bubble, x, lava.Top + 12 + (int)(Math.Sin((tick + x) * 0.08) * 5), 14, 6);
            }

            // Пол уровня — отдельная текстура floor_<level>.png, рисуется до
            // платформ, чтобы приподнятые площадки могли стоять поверх него.
            foreach (var fr in CurrentLevel.Floor)
            {
                DrawFloor(g, fr, CurrentLevel.LevelNumber);
            }

            // Платформы
            foreach (var p in CurrentLevel.Platforms)
            {
                DrawPlatform(g, p.Bounds, CurrentLevel.LevelNumber);
            }

            // Движущиеся платформы
            foreach (var mp in CurrentLevel.MovingPlatforms)
            {
                DrawPlatform(g, mp.Bounds, CurrentLevel.LevelNumber, isMoving: true);
            }

            // Шипы
            foreach (var sp in CurrentLevel.Spikes)
            {
                DrawSpikes(g, sp.Bounds);
            }

            // Враги
            foreach (var en in CurrentLevel.Enemies)
            {
                DrawEnemy(g, en);
            }

            // Рыбки
            foreach (var f in CurrentLevel.Fishes)
            {
                if (!f.Collected)
                {
                    int yo = f.BobOffset(tick);
                    // Пробуем PNG-спрайт рыбки (32×24)
                    var fishBmp = AssetManager.Get("fish");
                    if (fishBmp != null)
                    {
                        int fw = 28;
                        int fh = fw * fishBmp.Height / fishBmp.Width;
                        g.DrawImage(fishBmp, f.Position.X, f.Position.Y + yo, fw, fh);
                    }
                    else
                    {
                        DrawFish(g, f.Position.X, f.Position.Y + yo, 26, true);
                    }
                }
            }

            // Выход — дверь
            DrawExit(g, CurrentLevel.ExitDoor, CurrentLevel.CollectedFishCount() >= CurrentLevel.TotalFish);

            // Котик — PNG-спрайт, если есть, иначе процедурная отрисовка
            Rectangle catRect = new Rectangle((int)px, (int)py, PlayerW, PlayerH);
            string catSprite = !onGround ? "cat_jump" : "cat_idle";
            if (!AssetManager.TryDraw(g, catSprite, catRect, flipHorizontal: !facingRight))
            {
                Color catColor = Color.FromArgb(255, 170, 80);
                MenuForm.DrawCat(g, (int)px, (int)py, PlayerH, catColor, facingRight);
            }

            // Сбрасываем transform
            g.ResetTransform();
        }

        /// <summary>
        /// Рисует пол уровня цельной текстурой floor_<level>.png.
        /// Текстура имеет тот же размер, что и прямоугольник пола, поэтому
        /// рисуется как есть — без тайлинга и швов.
        /// Если PNG не найден — откатываемся на процедурную отрисовку.
        /// </summary>
        private void DrawFloor(Graphics g, Rectangle r, int levelNum)
        {
            string floorName = "floor_" + levelNum;
            var floorBmp = AssetManager.Get(floorName);
            if (floorBmp != null)
            {
                g.DrawImage(floorBmp, r);
                return;
            }

            // Fallback — процедурная отрисовка пола (если PNG не найден)
            Color top, bottom;
            if (levelNum == 1)
            {
                // Дворик: трава + земля
                top = Color.FromArgb(106, 178, 78);
                bottom = Color.FromArgb(96, 60, 30);
            }
            else if (levelNum == 2)
            {
                // Лавовый ручей: камень
                top = Color.FromArgb(118, 112, 125);
                bottom = Color.FromArgb(60, 58, 68);
            }
            else
            {
                // Лес: лесная земля
                top = Color.FromArgb(96, 65, 38);
                bottom = Color.FromArgb(50, 35, 22);
            }
            using (var b = new LinearGradientBrush(r, top, bottom, LinearGradientMode.Vertical))
                g.FillRectangle(b, r);
        }

        private void DrawPlatform(Graphics g, Rectangle r, int levelNum, bool isMoving = false)
        {
            // Пробуем PNG-тайл платформы
            string platName = isMoving ? "platform_moving" : ("platform_" + levelNum);
            if (AssetManager.TryDraw(g, platName, r))
            {
                // Для движущихся платформ добавляем жёлтый контур поверх PNG,
                // чтобы индикатор движения был заметен даже на пользовательском тайле.
                if (isMoving)
                {
                    using (var p = new Pen(Color.FromArgb(255, 230, 120), 2))
                        g.DrawRectangle(p, r);
                }
                return;
            }

            // Fallback — процедурная отрисовка
            Color top, side;
            if (levelNum == 1)
            {
                top = isMoving ? Color.FromArgb(180, 130, 80) : Color.FromArgb(140, 90, 50);
                side = Color.FromArgb(110, 70, 35);
            }
            else if (levelNum == 2)
            {
                top = Color.FromArgb(160, 110, 70);
                side = Color.FromArgb(110, 75, 45);
            }
            else
            {
                top = Color.FromArgb(90, 90, 100);
                side = Color.FromArgb(55, 55, 70);
            }
            using (var b = new SolidBrush(top)) g.FillRectangle(b, r);
            using (var b = new SolidBrush(side)) g.FillRectangle(b, r.X, r.Bottom - 4, r.Width, 4);
            using (var p = new Pen(Color.FromArgb(60, 0, 0, 0), 1))
            {
                for (int i = 4; i < r.Width; i += 12)
                    g.DrawLine(p, r.X + i, r.Y + 2, r.X + i, r.Y + 5);
            }
            if (isMoving)
            {
                using (var p = new Pen(Color.FromArgb(255, 230, 120), 2))
                    g.DrawRectangle(p, r);
            }
        }

        private void DrawSpikes(Graphics g, Rectangle r)
        {
            // Пробуем PNG-тайл шипов (60×20). Если ширина больше — тайл размножаем.
            var spikeBmp = AssetManager.Get("spikes");
            if (spikeBmp != null)
            {
                int tileW = spikeBmp.Width;
                int x = r.X;
                while (x < r.Right)
                {
                    int w = Math.Min(tileW, r.Right - x);
                    var dest = new Rectangle(x, r.Y, w, r.Height);
                    if (w < tileW)
                    {
                        // Режем тайл по ширине, чтобы не вылезать за r
                        g.DrawImage(spikeBmp, dest,
                            srcX: 0, srcY: 0, srcWidth: w, srcHeight: spikeBmp.Height,
                            srcUnit: GraphicsUnit.Pixel);
                    }
                    else
                    {
                        g.DrawImage(spikeBmp, dest);
                    }
                    x += tileW;
                }
                return;
            }

            // Fallback — процедурные шипы
            using (var b = new SolidBrush(Color.FromArgb(70, 70, 80)))
                g.FillRectangle(b, r);

            int count = Math.Max(1, r.Width / 10);
            int stepW = r.Width / count;
            Color spikeColor = Color.FromArgb(200, 200, 210);
            Color spikeDark = Color.FromArgb(140, 140, 150);
            for (int i = 0; i < count; i++)
            {
                int bx = r.X + i * stepW;
                Point[] tri = {
                    new Point(bx, r.Bottom),
                    new Point(bx + stepW/2, r.Top),
                    new Point(bx + stepW, r.Bottom)
                };
                using (var polygonBrush = new SolidBrush(spikeColor)) g.FillPolygon(polygonBrush, tri);
                Point[] tri2 = {
                    new Point(bx + stepW/2, r.Top),
                    new Point(bx + stepW, r.Bottom),
                    new Point(bx + stepW/2, r.Bottom)
                };
                using (var polygonBrush = new SolidBrush(spikeDark)) g.FillPolygon(polygonBrush, tri2);
            }
        }

        private void DrawEnemy(Graphics g, Enemy en)
        {
            var r = en.Bounds;

            // Пробуем PNG-спрайт собаки (40×40). Зеркально отражаем, если идёт влево.
            if (AssetManager.TryDraw(g, "dog", r, flipHorizontal: en.Direction < 0))
            {
                return;
            }

            // Fallback — процедурная собака
            Color body = Color.FromArgb(120, 75, 45);
            Color dark = Color.FromArgb(80, 50, 25);
            using (var b = new SolidBrush(body))
                g.FillRectangle(b, r.X, r.Y + r.Height/4, r.Width, r.Height*3/4);
            int headW = r.Width * 2 / 3;
            int headH = r.Height / 2;
            int hx = en.Direction > 0 ? r.Right - headW : r.X;
            using (var b = new SolidBrush(body))
                g.FillRectangle(b, hx, r.Y, headW, headH);
            Point[] ear1 = { new Point(hx, r.Y), new Point(hx, r.Y - 6), new Point(hx + 6, r.Y) };
            Point[] ear2 = { new Point(hx + headW - 6, r.Y), new Point(hx + headW, r.Y - 6), new Point(hx + headW, r.Y) };
            using (var polygonBrush = new SolidBrush(dark)) g.FillPolygon(polygonBrush, ear1);
            using (var polygonBrush = new SolidBrush(dark)) g.FillPolygon(polygonBrush, ear2);
            int eyeX = en.Direction > 0 ? hx + headW - 12 : hx + 4;
            g.FillEllipse(Brushes.White, eyeX, r.Y + 4, 5, 5);
            g.FillEllipse(Brushes.Black, eyeX + 2, r.Y + 5, 3, 3);
            bool step = (tick / 8) % 2 == 0;
            int legY = r.Bottom - 6;
            using (var b = new SolidBrush(dark))
            {
                g.FillRectangle(b, r.X + 4, legY + (step ? 0 : 2), 5, 6);
                g.FillRectangle(b, r.Right - 9, legY + (step ? 2 : 0), 5, 6);
            }
        }

        public static void DrawFish(Graphics g, int x, int y, int size, bool facingRight)
        {
            MenuForm.DrawFish(g, x, y, size, facingRight);
        }

        private void DrawExit(Graphics g, Rectangle r, bool ready)
        {
            // Пробуем PNG-спрайт двери (door_open или door_closed)
            string doorName = ready ? "door_open" : "door_closed";
            if (AssetManager.TryDraw(g, doorName, r))
            {
                // Текст над дверью рисуем поверх PNG
                string txt = ready ? "Выход открыт!" : "Собери рыбки";
                using (var f = new Font("Segoe UI", 9F, FontStyle.Bold))
                using (var b = new SolidBrush(ready ? Color.FromArgb(60, 120, 60) : Color.FromArgb(120, 60, 60)))
                {
                    using var sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    g.DrawString(txt, f, b, new RectangleF(Math.Clamp(r.X + r.Width / 2 - 70, 0, FieldWidth - 140), r.Y - 22, 140, 20), sf);
                }
                return;
            }

            // Fallback — процедурная дверь
            Color frame = Color.FromArgb(80, 50, 30);
            Color door = ready ? Color.FromArgb(220, 180, 90) : Color.FromArgb(140, 100, 60);
            using (var b = new SolidBrush(frame))
                g.FillRectangle(b, r.X - 4, r.Y - 4, r.Width + 8, r.Height + 4);
            using (var b = new SolidBrush(door))
                g.FillRectangle(b, r);

            using (var b = new SolidBrush(Color.FromArgb(60, 40, 20)))
                g.FillEllipse(b, r.Right - 12, r.Y + r.Height/2 - 3, 6, 6);

            string txt2 = ready ? "Выход открыт!" : "Собери рыбки";
            using (var f = new Font("Segoe UI", 9F, FontStyle.Bold))
            using (var b = new SolidBrush(ready ? Color.FromArgb(60, 120, 60) : Color.FromArgb(120, 60, 60)))
            {
                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                g.DrawString(txt2, f, b, new RectangleF(Math.Clamp(r.X + r.Width / 2 - 70, 0, FieldWidth - 140), r.Y - 22, 140, 20), sf);
            }
        }

        private void DrawHUD(Graphics g)
        {
            // Полоса HUD
            using (var b = new SolidBrush(Color.FromArgb(245, 240, 230)))
                g.FillRectangle(b, 0, 0, FieldWidth, HudHeight);
            using (var p = new Pen(Color.FromArgb(180, 160, 130), 1))
                g.DrawLine(p, 0, HudHeight, FieldWidth, HudHeight);

            using (var font = new Font("Segoe UI", 12F, FontStyle.Bold))
            {
                var lvl = CurrentLevel;
                string left = "Уровень " + lvl.LevelNumber + "/3  —  " + lvl.Name;
                string mid = "Рыбки: " + lvl.CollectedFishCount() + " / " + lvl.TotalFish;
                string right = "Время: " + timeRemaining + " с";

                using (var b = new SolidBrush(Color.FromArgb(70, 50, 30)))
                {
                    g.DrawString(left, font, b, 12, 18);
                    g.DrawString(mid, font, b, 320, 18);
                }
                // Время — цвет зависит от остатка
                Color timeColor = timeRemaining <= 10 ? Color.FromArgb(200, 50, 50) : Color.FromArgb(70, 50, 30);
                using (var b = new SolidBrush(timeColor))
                    g.DrawString(right, font, b, 620, 18);
            }
        }

        private void DrawFlash(Graphics g)
        {
            // Полупрозрачная подложка для текста
            using (var f = new Font("Segoe UI", 22F, FontStyle.Bold))
            {
                string msg = flashMessage;
                var size = g.MeasureString(msg, f);
                int bx = (FieldWidth - (int)size.Width) / 2 - 20;
                int by = (FieldHeight + HudHeight) / 2 - (int)size.Height / 2 - 10;
                int bw = (int)size.Width + 40;
                int bh = (int)size.Height + 20;

                using (var b = new SolidBrush(Color.FromArgb(200, 30, 30, 40)))
                    g.FillRoundedRectangle(b, bx, by, bw, bh, 12);
                using (var p = new Pen(Color.FromArgb(255, 230, 180), 2))
                    g.DrawRoundedRectangle(p, bx, by, bw, bh, 12);

                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                using (var b = new SolidBrush(Color.White))
                    g.DrawString(msg, f, b, new RectangleF(bx, by, bw, bh), sf);
            }
        }

        private void DrawPauseOverlay(Graphics g)
        {
            using (var b = new SolidBrush(Color.FromArgb(180, 0, 0, 0)))
                g.FillRectangle(b, 0, 0, FieldWidth, FieldHeight + HudHeight);
            using (var f = new Font("Segoe UI", 28F, FontStyle.Bold))
            using (var b = new SolidBrush(Color.White))
            {
                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                g.DrawString("Пауза", f, b,
                    new RectangleF(0, (FieldHeight + HudHeight) / 2 - 60, FieldWidth, 60), sf);
            }
            using (var f = new Font("Segoe UI", 12F))
            using (var b = new SolidBrush(Color.White))
            {
                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                g.DrawString("Нажмите P для продолжения, Esc — выход в меню", f, b,
                    new RectangleF(0, (FieldHeight + HudHeight) / 2 + 10, FieldWidth, 30), sf);
            }
        }
    }

    /// <summary>
    /// Расширения для рисования скруглённых прямоугольников (используются в HUD/флэш-сообщениях).
    /// </summary>
    internal static class GraphicsExtensions
    {
        public static void FillRoundedRectangle(this Graphics g, Brush b, int x, int y, int w, int h, int r)
        {
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            g.FillPath(b, path);
        }

        public static void DrawRoundedRectangle(this Graphics g, Pen p, int x, int y, int w, int h, int r)
        {
            using var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            g.DrawPath(p, path);
        }
    }
}
