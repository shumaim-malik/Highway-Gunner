using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WinFormsApp1
{
    public partial class Form1 : Form
    {
        // Processed sprites (white background removed + tightly cropped)
        private Bitmap roadImage;
        private Bitmap playerSprite;
        private Bitmap lightEnemySprite;
        private Bitmap heavyEnemySprite;
        private Bitmap bulletSprite;

        // Player state
        private float playerX;
        private float playerY;
        private int playerWidth = 56;
        private int playerHeight = 84;
        private float playerSpeed = 6.0f;

        // Jump state (J ya Shift dabane se car upar jump karti hai!)
        private bool isJumping = false;
        private int jumpTicks = 0;
        private const int JumpDuration = 34;   // ~0.55 sec jump
        private int jumpCooldown = 0;

        // Bullet, Enemy & Coin lists
        private List<RectangleF> playerBullets = new List<RectangleF>();
        private List<EnemyCar> enemyCars = new List<EnemyCar>();
        private List<RectangleF> coinsList = new List<RectangleF>();
        private Random rand = new Random();

        // Game counters
        private int score = 0;
        private int coins = 0;
        private int distanceTicks = 0;
        private int kms = 0;
        private int fireCooldown = 0;
        private int enemySpawnTimer = 0;
        private int coinSpawnTimer = 0;
        private float roadOffsetY = 0f;
        private float roadScrollSpeed = 3.5f;
        private float coinAnimAngle = 0f;

        // Keyboard flags (Left, Right, Up, Down — sab ek sath kaam karti hain!)
        private bool moveLeft = false;
        private bool moveRight = false;
        private bool moveUp = false;
        private bool moveDown = false;
        private bool isShooting = false;

        // Exact road boundaries measured from road image yellow lines
        private int roadLeft;
        private int roadRight;
        private int[] laneCenters = new int[4];

        // HUD Font
        private Font hudFont = new Font("Segoe UI", 10, FontStyle.Bold);
        private Font smallFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

        public Form1()
        {
            InitializeComponent();

            // Smooth 60 FPS rendering (flicker bilkul khatam)
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer,
                true
            );
            this.UpdateStyles();

            // Road image ko exact window size par ek baar resize karna
            roadImage = new Bitmap(this.ClientSize.Width, this.ClientSize.Height);
            using (Graphics gRoad = Graphics.FromImage(roadImage))
            {
                gRoad.InterpolationMode = InterpolationMode.HighQualityBicubic;
                gRoad.DrawImage(Resource.Background, 0, 0, this.ClientSize.Width, this.ClientSize.Height);
            }

            // White background hatana + crop karna
            // Green enemy car SEEDHI (UP) face karegi — road ke same direction mein!
            playerSprite = PrepareSprite(Resource.Player, false, false);
            lightEnemySprite = PrepareSprite(Resource.Low_HP_Enemy, false, false);
            heavyEnemySprite = PrepareSprite(Resource.High_HP_Enemy, false, false);
            bulletSprite = PrepareSprite(Resource.Fire, true, false); // Sirf 1 clean bullet

            // Player size aspect ratio ke mutabiq
            playerHeight = 84;
            playerWidth = (int)(playerHeight * ((float)playerSprite.Width / playerSprite.Height));

            CalculateRoadLanes();
        }

        private void CalculateRoadLanes()
        {
            roadLeft = (int)(this.ClientSize.Width * 0.1845f);
            roadRight = (int)(this.ClientSize.Width * 0.8142f);

            float laneWidth = (roadRight - roadLeft) / 4.0f;
            for (int i = 0; i < 4; i++)
            {
                laneCenters[i] = (int)(roadLeft + laneWidth * (i + 0.5f));
            }
        }

        // Fast LockBits se white background transparent aur image tightly crop karta hai
        private Bitmap PrepareSprite(Bitmap original, bool onlyLeftHalf, bool rotate180)
        {
            int srcWidth = onlyLeftHalf ? original.Width / 2 : original.Width;
            int srcHeight = original.Height;

            Rectangle srcRect = new Rectangle(0, 0, srcWidth, srcHeight);
            Bitmap clean = original.Clone(srcRect, PixelFormat.Format32bppArgb);

            BitmapData data = clean.LockBits(
                new Rectangle(0, 0, srcWidth, srcHeight),
                ImageLockMode.ReadWrite,
                PixelFormat.Format32bppArgb
            );

            int byteCount = Math.Abs(data.Stride) * srcHeight;
            byte[] pixels = new byte[byteCount];
            Marshal.Copy(data.Scan0, pixels, 0, byteCount);

            int minX = srcWidth;
            int minY = srcHeight;
            int maxX = 0;
            int maxY = 0;
            bool foundPixel = false;

            for (int y = 0; y < srcHeight; y++)
            {
                int rowStart = y * data.Stride;
                for (int x = 0; x < srcWidth; x++)
                {
                    int idx = rowStart + (x * 4);
                    byte b = pixels[idx];
                    byte g = pixels[idx + 1];
                    byte r = pixels[idx + 2];
                    byte a = pixels[idx + 3];

                    if (a < 30 || (r > 238 && g > 238 && b > 238))
                    {
                        pixels[idx + 3] = 0;
                    }
                    else
                    {
                        if (x < minX) minX = x;
                        if (y < minY) minY = y;
                        if (x > maxX) maxX = x;
                        if (y > maxY) maxY = y;
                        foundPixel = true;
                    }
                }
            }

            Marshal.Copy(pixels, 0, data.Scan0, byteCount);
            clean.UnlockBits(data);

            Bitmap cropped;
            if (foundPixel && maxX > minX && maxY > minY)
            {
                Rectangle cropRect = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
                cropped = clean.Clone(cropRect, PixelFormat.Format32bppArgb);
                clean.Dispose();
            }
            else
            {
                cropped = clean;
            }

            if (rotate180)
            {
                cropped.RotateFlip(RotateFlipType.Rotate180FlipNone);
            }

            return cropped;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            RestartGame();
        }

        private void RestartGame()
        {
            playerBullets.Clear();
            enemyCars.Clear();
            coinsList.Clear();

            score = 0;
            coins = 0;
            distanceTicks = 0;
            kms = 0;
            fireCooldown = 0;
            enemySpawnTimer = 0;
            coinSpawnTimer = 40;
            roadOffsetY = 0f;
            roadScrollSpeed = 3.5f;

            isJumping = false;
            jumpTicks = 0;
            jumpCooldown = 0;

            moveLeft = false;
            moveRight = false;
            moveUp = false;
            moveDown = false;
            isShooting = false;

            playerX = laneCenters[1] - (playerWidth / 2.0f);
            playerY = this.ClientSize.Height - playerHeight - 28;

            GameTimer.Start();
            this.Invalidate();
        }

        // Twin Guns: Left aur Right gun barrel se 2 bullets ek sath fire hoti hain
        private void FireTwinGuns()
        {
            float bulletW = 10f;
            float bulletH = 26f;

            float leftGunCenter = playerX + (playerWidth * 0.085f);
            float rightGunCenter = playerX + (playerWidth * 0.915f);
            float gunTopY = playerY - bulletH + 10f;

            playerBullets.Add(new RectangleF(leftGunCenter - bulletW / 2f, gunTopY, bulletW, bulletH));
            playerBullets.Add(new RectangleF(rightGunCenter - bulletW / 2f, gunTopY, bulletW, bulletH));
        }

        // Random lane mein bina overlap ke Light (2 HP) ya Heavy (20 HP) enemy car spawn
        private void SpawnEnemy()
        {
            int laneIndex = rand.Next(0, laneCenters.Length);
            int roll = rand.Next(1, 11);

            Bitmap sprite;
            int width;
            int height;
            int hp;
            float baseForwardSpeed;
            int points;
            int coinReward;

            if (roll <= 7)
            {
                // Light Green Car: 2 bullets mein destroy
                sprite = lightEnemySprite;
                height = 76;
                width = (int)(height * ((float)sprite.Width / sprite.Height));
                hp = 2;
                baseForwardSpeed = 2.4f;
                points = 10;
                coinReward = 2;
            }
            else
            {
                // Heavy Tank: 20 bullets mein destroy
                sprite = heavyEnemySprite;
                height = 90;
                width = (int)(height * ((float)sprite.Width / sprite.Height));
                hp = 20;
                baseForwardSpeed = 1.4f;
                points = 100;
                coinReward = 10;
            }

            float spawnX = laneCenters[laneIndex] - (width / 2.0f);
            float spawnY = -height - 20;

            // Check karein ke us lane ke top par pehle se koi car toh nahi hai
            Rectangle checkArea = new Rectangle((int)spawnX - 8, (int)spawnY - 40, width + 16, height + 115);
            for (int i = 0; i < enemyCars.Count; i++)
            {
                if (checkArea.IntersectsWith(enemyCars[i].GetBounds()))
                {
                    return;
                }
            }

            EnemyCar enemy = new EnemyCar(sprite, spawnX, spawnY, width, height, hp, baseForwardSpeed, points, coinReward);
            enemyCars.Add(enemy);
        }

        // Road par gold coins ki line spawn karta hai
        private void SpawnCoinLine()
        {
            int laneIndex = rand.Next(0, laneCenters.Length);
            int count = rand.Next(3, 5);
            int coinSize = 24;
            float x = laneCenters[laneIndex] - (coinSize / 2.0f);

            for (int i = 0; i < count; i++)
            {
                coinsList.Add(new RectangleF(x, -30 - (i * 38), coinSize, coinSize));
            }
        }

        private void GameTimer_Tick(object sender, EventArgs e)
        {
            coinAnimAngle = coinAnimAngle + 0.16f;

            // Road aur enemy cars dono ki speed aahista aahista barhti hai (start mein aaram se!)
            if (roadScrollSpeed < 10.5f)
            {
                roadScrollSpeed = roadScrollSpeed + 0.0012f;
            }

            // 1. Road scroll animation
            roadOffsetY = roadOffsetY + roadScrollSpeed;
            if (roadOffsetY >= this.ClientSize.Height)
            {
                roadOffsetY = roadOffsetY - this.ClientSize.Height;
            }

            // 2. Full 4-Way Movement (Left, Right, Up, Down — sab keys ek sath chalti hain!)
            float dx = 0f;
            float dy = 0f;
            if (moveLeft) dx = dx - 1f;
            if (moveRight) dx = dx + 1f;
            if (moveUp) dy = dy - 1f;
            if (moveDown) dy = dy + 1f;

            // Diagonal speed balance
            if (dx != 0f && dy != 0f)
            {
                dx = dx * 0.7071f;
                dy = dy * 0.7071f;
            }

            playerX = playerX + (dx * playerSpeed);
            playerY = playerY + (dy * playerSpeed);

            if (playerX < roadLeft + 2) playerX = roadLeft + 2;
            if (playerX + playerWidth > roadRight - 2) playerX = roadRight - 2 - playerWidth;
            if (playerY < 45) playerY = 45;
            if (playerY + playerHeight > this.ClientSize.Height - 22) playerY = this.ClientSize.Height - 22 - playerHeight;

            // 3. Jump Timer
            if (jumpCooldown > 0) jumpCooldown--;
            if (isJumping)
            {
                jumpTicks++;
                if (jumpTicks >= JumpDuration)
                {
                    isJumping = false;
                    jumpTicks = 0;
                    jumpCooldown = 25;
                }
            }

            // 4. Twin-Gun Fire + Cooldown (jump ke dauran bhi shoot kar sakte hain!)
            if (fireCooldown > 0) fireCooldown--;
            if (isShooting && fireCooldown == 0)
            {
                FireTwinGuns();
                fireCooldown = 8;
            }

            // 5. Bullets move + Enemy collision check
            for (int i = playerBullets.Count - 1; i >= 0; i--)
            {
                RectangleF b = playerBullets[i];
                b.Y = b.Y - 13f;
                playerBullets[i] = b;

                bool bulletHit = false;
                Rectangle bulletRect = Rectangle.Round(b);

                for (int j = enemyCars.Count - 1; j >= 0; j--)
                {
                    EnemyCar enemy = enemyCars[j];
                    if (bulletRect.IntersectsWith(enemy.GetBounds()))
                    {
                        bulletHit = true;
                        bool destroyed = enemy.TakeDamage(1);
                        if (destroyed)
                        {
                            score = score + enemy.Points;
                            coins = coins + enemy.Coins;
                            enemyCars.RemoveAt(j);
                        }
                        break;
                    }
                }

                if (bulletHit || b.Bottom < 0)
                {
                    playerBullets.RemoveAt(i);
                }
            }

            // 6. Enemy cars move WITH anti-overlap (koi gaari dusri gaari ke upar/neeche se nahi jayegi!)
            // Bubble sort: neeche wali cars (bari Y) pehle process hongi
            for (int a = 0; a < enemyCars.Count - 1; a++)
            {
                for (int b = a + 1; b < enemyCars.Count; b++)
                {
                    if (enemyCars[b].Y > enemyCars[a].Y)
                    {
                        EnemyCar temp = enemyCars[a];
                        enemyCars[a] = enemyCars[b];
                        enemyCars[b] = temp;
                    }
                }
            }

            int minGap = 14;
            for (int j = 0; j < enemyCars.Count; j++)
            {
                EnemyCar enemy = enemyCars[j];
                // Har enemy car bilkul road ki speed ke sath move hogi!
                enemy.Move(roadScrollSpeed);

                // Check karein ke neeche koi car pehle se same lane mein toh nahi
                for (int k = 0; k < j; k++)
                {
                    EnemyCar carBelow = enemyCars[k];
                    float horizDist = Math.Abs(enemy.GetCenterX() - carBelow.GetCenterX());
                    float minHoriz = (enemy.Width + carBelow.Width) * 0.48f;

                    if (horizDist < minHoriz && enemy.Y < carBelow.Y)
                    {
                        float maxAllowedY = carBelow.Y - enemy.Height - minGap;
                        if (enemy.Y > maxAllowedY)
                        {
                            enemy.Y = maxAllowedY; // Safe gap rakho, overlap na ho!
                        }
                    }
                }
            }

            // Enemy crash with Player (agar Jump kar raha ho toh upar se nikal jayega!)
            Rectangle playerRect = new Rectangle((int)playerX + 6, (int)playerY + 6, playerWidth - 12, playerHeight - 12);

            for (int j = enemyCars.Count - 1; j >= 0; j--)
            {
                EnemyCar enemy = enemyCars[j];

                if (!isJumping && enemy.GetBounds().IntersectsWith(playerRect))
                {
                    GameTimer.Stop();
                    this.Invalidate();
                    MessageBox.Show(
                        "Game Over!\nKMS: " + kms + "\nScore: " + score + "\nCoins: " + coins,
                        "Highway Gunner"
                    );
                    RestartGame();
                    return;
                }
                else if (enemy.Y > this.ClientSize.Height)
                {
                    enemyCars.RemoveAt(j);
                }
            }

            // 7. Coins move & pickup check
            for (int i = coinsList.Count - 1; i >= 0; i--)
            {
                RectangleF c = coinsList[i];
                c.Y = c.Y + roadScrollSpeed * 0.9f;
                coinsList[i] = c;

                if (Rectangle.Round(c).IntersectsWith(playerRect))
                {
                    coins = coins + 5;
                    score = score + 5;
                    coinsList.RemoveAt(i);
                }
                else if (c.Y > this.ClientSize.Height + 30)
                {
                    coinsList.RemoveAt(i);
                }
            }

            // 8. Spawners
            enemySpawnTimer++;
            if (enemySpawnTimer >= 46)
            {
                SpawnEnemy();
                enemySpawnTimer = 0;
            }

            coinSpawnTimer--;
            if (coinSpawnTimer <= 0)
            {
                SpawnCoinLine();
                coinSpawnTimer = rand.Next(130, 210);
            }

            // 9. KMS counter
            distanceTicks++;
            if (distanceTicks >= 18)
            {
                kms++;
                distanceTicks = 0;
            }

            this.Invalidate();
        }

        // Smooth 60 FPS Drawing
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int w = this.ClientSize.Width;
            int h = this.ClientSize.Height;

            // 1. Scrolling Road
            g.DrawImage(roadImage, 0, roadOffsetY, w, h + 1);
            g.DrawImage(roadImage, 0, roadOffsetY - h, w, h + 1);

            // 2. Gold Coins
            for (int i = 0; i < coinsList.Count; i++)
            {
                DrawCoin(g, coinsList[i]);
            }

            // 3. Player Bullets
            for (int i = 0; i < playerBullets.Count; i++)
            {
                RectangleF b = playerBullets[i];
                g.DrawImage(bulletSprite, b.X, b.Y, b.Width, b.Height);
            }

            // 4. Enemy Cars + HP Bars
            for (int j = 0; j < enemyCars.Count; j++)
            {
                enemyCars[j].Draw(g);
            }

            // 5. Player Car (jump arc + shadow when jumping!)
            DrawPlayerCar(g);

            // 6. Simple Clean Top HUD Bar
            using (SolidBrush hudBg = new SolidBrush(Color.FromArgb(195, 15, 15, 15)))
            {
                g.FillRectangle(hudBg, 0, 0, w, 36);
            }

            g.DrawString("KMS: " + kms, hudFont, Brushes.White, 24, 9);
            g.DrawString("SCORE: " + score, hudFont, Brushes.Yellow, 165, 9);
            g.DrawString("COINS: $" + coins, hudFont, Brushes.Gold, 320, 9);

            // Tiny bottom controls reminder
            using (SolidBrush hintBg = new SolidBrush(Color.FromArgb(135, 0, 0, 0)))
            {
                g.FillRectangle(hintBg, 0, h - 20, w, 20);
            }
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            g.DrawString("Arrows / WASD: Move   |   Space: Fire   |   J / Shift: Jump", smallFont, Brushes.White, w / 2f, h - 18, sf);
        }

        private void DrawCoin(Graphics g, RectangleF c)
        {
            float cx = c.X + c.Width / 2f;
            float coinW = c.Width * (0.65f + 0.35f * (float)Math.Abs(Math.Cos(coinAnimAngle)));
            float coinX = cx - coinW / 2f;

            using (SolidBrush glow = new SolidBrush(Color.FromArgb(80, 255, 215, 0)))
            {
                g.FillEllipse(glow, c.X - 3, c.Y - 3, c.Width + 6, c.Height + 6);
            }
            using (SolidBrush outer = new SolidBrush(Color.FromArgb(245, 190, 20)))
            {
                g.FillEllipse(outer, coinX, c.Y, coinW, c.Height);
            }
            if (coinW > 8)
            {
                using (SolidBrush inner = new SolidBrush(Color.FromArgb(255, 238, 90)))
                {
                    g.FillEllipse(inner, coinX + 3, c.Y + 3, coinW - 6, c.Height - 6);
                }
            }
            using (Pen rim = new Pen(Color.FromArgb(145, 95, 0), 1.5f))
            {
                g.DrawEllipse(rim, coinX, c.Y, coinW, c.Height);
            }
            if (coinW > 12)
            {
                StringFormat sf = new StringFormat();
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString("$", smallFont, Brushes.SaddleBrown, new RectangleF(coinX, c.Y + 1, coinW, c.Height), sf);
            }
        }

        private void DrawPlayerCar(Graphics g)
        {
            if (isJumping)
            {
                // Smooth jump height arc: 0 -> 1 -> 0
                float progress = (float)jumpTicks / JumpDuration;
                float arc = (float)Math.Sin(progress * Math.PI);
                float lift = arc * 20f;
                float scale = 1.0f + (arc * 0.25f);

                // Ground shadow
                using (SolidBrush shadow = new SolidBrush(Color.FromArgb(115, 0, 0, 0)))
                {
                    g.FillEllipse(shadow, playerX + 6 + (arc * 8), playerY + 10 + (arc * 10), playerWidth - 8, playerHeight - 6);
                }

                float drawW = playerWidth * scale;
                float drawH = playerHeight * scale;
                float drawX = playerX - (drawW - playerWidth) / 2f;
                float drawY = playerY - (drawH - playerHeight) / 2f - lift;

                g.DrawImage(playerSprite, drawX, drawY, drawW, drawH);
            }
            else
            {
                g.DrawImage(playerSprite, playerX, playerY, playerWidth, playerHeight);
            }
        }

        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A) moveLeft = true;
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.D) moveRight = true;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.W) moveUp = true;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.S) moveDown = true;
            if (e.KeyCode == Keys.Space) isShooting = true;

            if ((e.KeyCode == Keys.J || e.KeyCode == Keys.ShiftKey) && !isJumping && jumpCooldown == 0)
            {
                isJumping = true;
                jumpTicks = 0;
            }
        }

        private void Form1_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A) moveLeft = false;
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.D) moveRight = false;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.W) moveUp = false;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.S) moveDown = false;
            if (e.KeyCode == Keys.Space) isShooting = false;
        }
    }
}
