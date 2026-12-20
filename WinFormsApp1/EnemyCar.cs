using System.Drawing;

namespace WinFormsApp1
{
    public class EnemyCar
    {
        public Image Sprite;
        public float X;
        public float Y;
        public int Width;
        public int Height;
        public int CurrentHp;
        public int MaxHp;
        public float BaseForwardSpeed; // Car ki apni speed road par
        public int Points;
        public int Coins;

        public EnemyCar(Image sprite, float x, float y, int width, int height, int hp, float baseForwardSpeed, int points, int coins)
        {
            Sprite = sprite;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            CurrentHp = hp;
            MaxHp = hp;
            BaseForwardSpeed = baseForwardSpeed;
            Points = points;
            Coins = coins;
        }

        public Rectangle GetBounds()
        {
            return new Rectangle((int)X, (int)Y, Width, Height);
        }

        public float GetCenterX()
        {
            return X + Width / 2f;
        }

        // Bullet lagne par HP kam karta hai; 0 hone par true return karta hai
        public bool TakeDamage(int dmg)
        {
            CurrentHp = CurrentHp - dmg;
            if (CurrentHp < 0)
            {
                CurrentHp = 0;
            }
            return CurrentHp <= 0;
        }

        // Car ko neeche move karta hai
        public void Move(float downSpeed)
        {
            Y = Y + downSpeed;
        }

        // Car aur uska HP bar screen par draw karta hai
        public void Draw(Graphics g)
        {
            g.DrawImage(Sprite, X, Y, Width, Height);

            int barWidth = Width - 4;
            int barHeight = 6;
            float barX = X + 2;
            float barY = Y - 9;

            float ratio = (float)CurrentHp / MaxHp;
            int fillWidth = (int)(barWidth * ratio);

            using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(190, 20, 20, 20)))
            {
                g.FillRectangle(bgBrush, barX, barY, barWidth, barHeight);
            }

            Color barColor = Color.LimeGreen;
            if (ratio <= 0.35f)
            {
                barColor = Color.Red;
            }
            else if (ratio <= 0.7f)
            {
                barColor = Color.Orange;
            }

            if (fillWidth > 0)
            {
                using (SolidBrush fillBrush = new SolidBrush(barColor))
                {
                    g.FillRectangle(fillBrush, barX, barY, fillWidth, barHeight);
                }
            }

            using (Pen borderPen = new Pen(Color.Black, 1))
            {
                g.DrawRectangle(borderPen, barX, barY, barWidth, barHeight);
            }
        }
    }
}
