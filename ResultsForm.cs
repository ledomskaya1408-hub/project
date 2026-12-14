using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CatFishGame
{
    /// <summary>
    /// Экран итогов. Показывает, выиграл ли игрок, сколько рыбок собрал,
    /// сколько времени потратил, какой итоговый счёт, а также предлагает
    /// вернуться в меню (после победы также можно начать заново).
    /// </summary>
    public class ResultsForm : Form
    {
        private bool victory;
        private string lossReason;
        private int totalFish;
        private int timeUsed;
        private int levelReached;
        private int totalLevels;

        private Button btnAgain;
        private Button btnMenu;

        public ResultsForm(bool victory, int totalFish, int timeUsed, int levelReached, int totalLevels, string lossReason = null)
        {
            this.victory = victory;
            this.lossReason = lossReason ?? "Игра окончена.";
            this.totalFish = totalFish;
            this.timeUsed = timeUsed;
            this.levelReached = levelReached;
            this.totalLevels = totalLevels;

            this.Text = victory ? "Победа!" : "Игра окончена";
            this.ClientSize = new Size(560, 520);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.DoubleBuffered = true;
            this.Font = new Font("Segoe UI", 11F);

            BuildControls();
        }

        private void BuildControls()
        {
            btnAgain = new Button();
            btnAgain.Text = "Играть снова";
            btnAgain.Size = new Size(200, 46);
            btnAgain.Location = new Point(80, 430);
            btnAgain.BackColor = victory ? Color.FromArgb(255, 180, 100) : Color.FromArgb(120, 160, 220);
            btnAgain.FlatStyle = FlatStyle.Flat;
            btnAgain.FlatAppearance.BorderSize = 0;
            btnAgain.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            btnAgain.ForeColor = Color.White;
            btnAgain.Click += BtnAgain_Click;

            btnMenu = new Button();
            btnMenu.Text = "В меню";
            btnMenu.Size = new Size(200, 46);
            btnMenu.Location = new Point(victory ? 300 : 180, 430);
            btnMenu.BackColor = Color.FromArgb(150, 150, 160);
            btnMenu.FlatStyle = FlatStyle.Flat;
            btnMenu.FlatAppearance.BorderSize = 0;
            btnMenu.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            btnMenu.ForeColor = Color.White;
            btnMenu.Click += BtnMenu_Click;

            if (victory) this.Controls.Add(btnAgain);
            else btnAgain.Dispose();
            this.Controls.Add(btnMenu);
        }

        private void BtnAgain_Click(object sender, EventArgs e)
        {
            if (!victory) return;
            DialogResult = DialogResult.Retry;
            Close();
        }

        private void BtnMenu_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Фон-градиент
            Color top, bottom;
            if (victory)
            {
                top = Color.FromArgb(255, 240, 200);
                bottom = Color.FromArgb(255, 210, 150);
            }
            else
            {
                top = Color.FromArgb(80, 90, 110);
                bottom = Color.FromArgb(40, 50, 70);
            }
            using (var bg = new LinearGradientBrush(this.ClientRectangle, top, bottom, LinearGradientMode.Vertical))
            {
                g.FillRectangle(bg, this.ClientRectangle);
            }

            // Иллюстрация: котик + рыбка (при победе котик счастлив, при проигрыше — грустный)
            int cx = this.ClientSize.Width / 2;

            // Пробуем PNG-спрайт котика
            Rectangle catRect = new Rectangle(cx - 50, 50, 100, 100 * 56 / 60);
            if (!AssetManager.TryDraw(g, "cat_idle", catRect))
            {
                MenuForm.DrawCat(g, cx - 50, 50, 100,
                    victory ? Color.FromArgb(255, 170, 80) : Color.FromArgb(170, 130, 90),
                    facingRight: true);
            }

            // Рыбка рядом — при победе
            if (victory)
            {
                Rectangle fishRect = new Rectangle(cx + 80, 90, 40, 40 * 24 / 32);
                if (!AssetManager.TryDraw(g, "fish", fishRect))
                {
                    MenuForm.DrawFish(g, cx + 80, 90, 32, false);
                }
            }

            // Заголовок
            string title = victory ? "Победа!" : "Игра окончена";
            using (var titleFont = new Font("Segoe UI", 32F, FontStyle.Bold))
            using (var titleBrush = new SolidBrush(victory ? Color.FromArgb(80, 50, 30) : Color.White))
            {
                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                g.DrawString(title, titleFont, titleBrush,
                    new RectangleF(0, 170, this.ClientSize.Width, 60), sf);
            }

            // Подзаголовок
            string sub = victory
                ? "Котик собрал все рыбки и выбрался из подземелья!"
                : lossReason;
            using (var subFont = new Font("Segoe UI", 12F))
            using (var subBrush = new SolidBrush(victory ? Color.FromArgb(110, 80, 50) : Color.FromArgb(220, 220, 230)))
            {
                using var sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                g.DrawString(sub, subFont, subBrush,
                    new RectangleF(40, 235, this.ClientSize.Width - 80, 30), sf);
            }

            // Таблица результатов
            DrawResultsTable(g, 80, 280);
        }

        private void DrawResultsTable(Graphics g, int x, int y)
        {
            // Итоговый счёт: рыбки * 100 + бонус за время (только при победе)
            int fishScore = totalFish * 100;
            int timeBonus = victory ? Math.Max(0, 300 - timeUsed) * 2 : 0;
            int totalScore = fishScore + timeBonus;

            // Рамка таблицы
            int w = this.ClientSize.Width - 2 * x;
            int h = 130;
            using (var b = new SolidBrush(Color.FromArgb(20, 0, 0, 0)))
                GraphicsExtensions.FillRoundedRectangle(g, b, x - 6, y - 6, w + 12, h + 12, 8);

            // Цвет текста зависит от темы
            Color textColor = victory ? Color.FromArgb(60, 40, 20) : Color.White;
            Color valueColor = victory ? Color.FromArgb(120, 70, 30) : Color.FromArgb(255, 230, 120);
            using (var font1 = new Font("Segoe UI", 12F))
            using (var font2 = new Font("Segoe UI", 14F, FontStyle.Bold))
            using (var b1 = new SolidBrush(textColor))
            using (var b2 = new SolidBrush(valueColor))
            {
                int lineH = 26;
                DrawRow(g, x + 12, y + 8, "Собрано рыбок:", totalFish.ToString(), font1, font2, b1, b2);
                DrawRow(g, x + 12, y + 8 + lineH, "Пройдено уровней:",
                    levelReached + " / " + totalLevels, font1, font2, b1, b2);
                DrawRow(g, x + 12, y + 8 + lineH * 2, "Затраченное время:",
                    FormatTime(timeUsed), font1, font2, b1, b2);
                DrawRow(g, x + 12, y + 8 + lineH * 3, "Итоговый счёт:",
                    totalScore.ToString() + " очк.", font1, font2, b1, b2);
            }
        }

        private void DrawRow(Graphics g, int x, int y, string label, string value,
            Font fontLabel, Font fontValue, Brush labelBrush, Brush valueBrush)
        {
            g.DrawString(label, fontLabel, labelBrush, x, y);
            var size = g.MeasureString(value, fontValue);
            g.DrawString(value, fontValue, valueBrush,
                this.ClientSize.Width - x - size.Width - 12, y - 1);
        }

        private string FormatTime(int seconds)
        {
            int m = seconds / 60;
            int s = seconds % 60;
            return m.ToString("0") + " мин " + s.ToString("00") + " с";
        }
    }
}
