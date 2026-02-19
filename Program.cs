using Raylib_cs;
using System.Numerics;
using System.IO;

class Program
{
    // Durumlar
    enum State { MENU, GARAGE, PLAY, PAUSE, GAMEOVER, LEVEL_UP, VICTORY }
    static State currentState = State.MENU;
    
    // Veriler
    static int XP = 0, UnlockedMaps = 1, MotorLv = 1, ArmorLv = 1, GunLv = 1, currentLevel = 1;
    static string saveFile = "tank_final_safe.txt";

    // Sınıflar
    class Bullet { public Vector2 pos, vel; public bool active, isEnemy; }
    class Tank {
        public Vector2 pos;
        public float bodyAngle, turretAngle, hp, maxHp, speed, fireRate, fireTimer;
        public Color color;
        public void Draw(float sx, float sy) {
            Vector2 s = new Vector2(sx, sy);
            // Tank gövdesi ve taret
            Raylib.DrawRectanglePro(new Rectangle(pos.X + s.X, pos.Y + s.Y, 50, 40), new Vector2(25, 20), bodyAngle, color);
            Raylib.DrawRectanglePro(new Rectangle(pos.X + s.X, pos.Y + s.Y, 35, 12), new Vector2(0, 6), turretAngle, Color.DarkGray);
        }
    }

    static Tank player;
    static Tank boss = null;
    static List<Tank> enemies = new List<Tank>();
    static List<Bullet> bullets = new List<Bullet>();
    static float screenShake = 0;
    static Random rng = new Random();

    static void Main()
    {
        Raylib.InitWindow(1200, 900, "TANK WARS: SUPREME");
        Raylib.SetTargetFPS(60);
        LoadData();

        while (!Raylib.WindowShouldClose())
        {
            float dt = Raylib.GetFrameTime();

            // --- SADECE P TUŞU İLE DURAKLATMA ---
            if (Raylib.IsKeyPressed(KeyboardKey.P)) {
                if (currentState == State.PLAY) currentState = State.PAUSE;
                else if (currentState == State.PAUSE) currentState = State.PLAY;
            }

            UpdateLogic(dt);

            Raylib.BeginDrawing();
            Color bg = (currentState == State.PLAY || currentState == State.PAUSE) ? GetLevelMapColor(currentLevel) : new Color(15, 15, 20, 255);
            Raylib.ClearBackground(bg);
            DrawUI();
            Raylib.EndDrawing();
        }
        Raylib.CloseWindow();
    }

    static void UpdateLogic(float dt) {
        switch (currentState) {
            case State.MENU:
                if (Raylib.IsKeyPressed(KeyboardKey.Space)) { currentLevel = 1; StartLevel(1); }
                if (Raylib.IsKeyPressed(KeyboardKey.G)) currentState = State.GARAGE;
                break;
            case State.PLAY: UpdatePlayLoop(dt); break;
            case State.PAUSE:
                if (Raylib.IsKeyPressed(KeyboardKey.M)) { currentState = State.MENU; boss = null; enemies.Clear(); bullets.Clear(); }
                if (Raylib.IsKeyPressed(KeyboardKey.G)) currentState = State.GARAGE;
                break;
            case State.LEVEL_UP:
                if (Raylib.IsKeyPressed(KeyboardKey.Space)) {
                    if (currentLevel >= 15) currentState = State.VICTORY;
                    else { currentLevel++; StartLevel(currentLevel); }
                }
                break;
            case State.GARAGE:
                if (Raylib.IsKeyPressed(KeyboardKey.M) && XP >= 500) { MotorLv++; XP -= 500; SaveData(); }
                if (Raylib.IsKeyPressed(KeyboardKey.A) && XP >= 500) { ArmorLv++; XP -= 500; SaveData(); }
                if (Raylib.IsKeyPressed(KeyboardKey.S) && XP >= 500) { GunLv++; XP -= 500; SaveData(); }
                if (Raylib.IsKeyPressed(KeyboardKey.Escape)) currentState = (player != null ? State.PAUSE : State.MENU);
                break;
            case State.VICTORY:
            case State.GAMEOVER:
                if (Raylib.IsKeyPressed(KeyboardKey.R)) currentState = State.MENU;
                break;
        }
    }

    static void UpdatePlayLoop(float dt) {
        if (screenShake > 0) screenShake *= 0.9f;

        // --- SINIR KONTROLLERİ ---
        if (Raylib.IsKeyDown(KeyboardKey.W)) player.pos += MoveVec(player.bodyAngle, player.speed);
        if (Raylib.IsKeyDown(KeyboardKey.S)) player.pos -= MoveVec(player.bodyAngle, player.speed * 0.5f);
        player.pos.X = Math.Clamp(player.pos.X, 30, 1170);
        player.pos.Y = Math.Clamp(player.pos.Y, 30, 870);

        if (Raylib.IsKeyDown(KeyboardKey.A)) player.bodyAngle -= 4;
        if (Raylib.IsKeyDown(KeyboardKey.D)) player.bodyAngle += 4;
        player.turretAngle = MathF.Atan2(Raylib.GetMouseY() - player.pos.Y, Raylib.GetMouseX() - player.pos.X) * 180 / MathF.PI;

        // Ateş
        player.fireTimer += dt;
        if (Raylib.IsMouseButtonPressed(MouseButton.Left) && player.fireTimer >= player.fireRate) {
            bullets.Add(new Bullet { pos = player.pos, vel = MoveVec(player.turretAngle, 14), active = true, isEnemy = false });
            player.fireTimer = 0;
            screenShake = 6;
        }

        // Boss Çıkış Mantığı
        if (enemies.Count == 0 && boss == null) {
            boss = new Tank { pos = new Vector2(600, 200), hp = 500 + (currentLevel * 150), maxHp = 500 + (currentLevel * 150), color = Color.Purple };
        }

        UpdateEntities(dt);
        if (player.hp <= 0) currentState = State.GAMEOVER;
    }

    static void UpdateEntities(float dt) {
        // Düşmanlar
        foreach (var e in enemies) {
            e.bodyAngle = LerpAngle(e.bodyAngle, MathF.Atan2(player.pos.Y - e.pos.Y, player.pos.X - e.pos.X) * 180 / MathF.PI, 0.05f);
            e.pos += MoveVec(e.bodyAngle, 1.8f);
            if ((e.fireTimer += dt) > 2.0f) {
                bullets.Add(new Bullet { pos = e.pos, vel = MoveVec(e.bodyAngle, 7), active = true, isEnemy = true });
                e.fireTimer = 0;
            }
        }

        // Boss
        if (boss != null) {
            boss.turretAngle += 2.5f;
            boss.fireTimer += dt;
            if (boss.fireTimer > 1.2f) {
                for (int i = 0; i < 360; i += 45) bullets.Add(new Bullet { pos = boss.pos, vel = MoveVec(i + boss.turretAngle, 6), active = true, isEnemy = true });
                boss.fireTimer = 0;
            }
        }

        // Mermiler
        for (int i = 0; i < bullets.Count; i++) {
            var b = bullets[i]; b.pos += b.vel;
            if (b.isEnemy && Vector2.Distance(b.pos, player.pos) < 25) {
                player.hp -= 10; b.active = false; screenShake = 12;
            } else if (!b.isEnemy) {
                foreach (var e in enemies) if (Vector2.Distance(b.pos, e.pos) < 30) { e.hp -= 50; b.active = false; if (e.hp <= 0) XP += 100; break; }
                if (boss != null && Vector2.Distance(b.pos, boss.pos) < 60) {
                    boss.hp -= 30; b.active = false; screenShake = 8;
                    if (boss.hp <= 0) { XP += 500; boss = null; currentState = State.LEVEL_UP; SaveData(); }
                }
            }
            if (b.pos.X < -50 || b.pos.X > 1250 || b.pos.Y < -50 || b.pos.Y > 950) b.active = false;
            if (!b.active) bullets.RemoveAt(i--);
        }
        enemies.RemoveAll(e => e.hp <= 0);
    }

    static void DrawUI() {
        float sx = (float)rng.NextDouble() * screenShake, sy = (float)rng.NextDouble() * screenShake;
        switch (currentState) {
            case State.PLAY:
                DrawWorld(sx, sy);
                break;
            case State.PAUSE:
                DrawWorld(0, 0);
                Raylib.DrawRectangle(0, 0, 1200, 900, new Color(0, 0, 0, 150));
                Raylib.DrawText("DURAKLATILDI", 430, 350, 50, Color.Gold);
                Raylib.DrawText("[P] DEVAM ET  [G] GARAJ  [M] MENÜ", 400, 450, 20, Color.White);
                break;
            case State.LEVEL_UP:
                Raylib.DrawText($"SEVİYE {currentLevel} BİTTİ!", 380, 400, 50, Color.Lime);
                Raylib.DrawText("SONRAKİ SEVİYE İÇİN [SPACE]", 410, 480, 20, Color.White);
                break;
            case State.VICTORY:
                Raylib.DrawText("TEBRİKLER! DÜNYA SENİN!", 300, 400, 50, Color.Gold);
                Raylib.DrawText("MENÜ İÇİN [R]", 520, 500, 20, Color.Gray);
                break;
            case State.MENU:
                Raylib.DrawText("TANK WARS SUPREME", 360, 350, 55, Color.Gold);
                Raylib.DrawText("[SPACE] BAŞLA  [G] GARAJ", 450, 450, 20, Color.White);
                break;
            case State.GARAGE:
                Raylib.DrawText("Hangar - Geliştirmeler", 400, 200, 40, Color.SkyBlue);
                Raylib.DrawText($"[M] Motor (Hız) Lv: {MotorLv}\n[A] Zırh (Can) Lv: {ArmorLv}\n[S] Top (Hasar) Lv: {GunLv}\n\nXP: {XP}", 450, 350, 25, Color.White);
                Raylib.DrawText("[ESC] GERİ DÖN", 500, 700, 20, Color.Gray);
                break;
            case State.GAMEOVER:
                Raylib.DrawText("TANK YOK EDİLDİ!", 420, 400, 50, Color.Red);
                Raylib.DrawText("YENİDEN BAŞLA [R]", 500, 500, 20, Color.White);
                break;
        }
    }

    static void DrawWorld(float sx, float sy) {
        foreach (var b in bullets) Raylib.DrawCircleV(b.pos + new Vector2(sx, sy), 4, b.isEnemy ? Color.Red : Color.Yellow);
        foreach (var e in enemies) e.Draw(sx, sy);
        if (boss != null) {
            boss.Draw(sx, sy);
            Raylib.DrawRectangle(400, 30, (int)(boss.hp / (boss.maxHp / 400f)), 15, Color.Red);
            Raylib.DrawText("BOSS", 570, 50, 20, Color.White);
        }
        player.Draw(sx, sy);
        Raylib.DrawRectangle(20, 860, (int)player.hp * 2, 15, Color.Green);
        Raylib.DrawText($"LEVEL: {currentLevel} | HP: {(int)player.hp} | XP: {XP}", 20, 20, 25, Color.White);
    }

    static void StartLevel(int lvl) {
        enemies.Clear(); bullets.Clear(); boss = null;
        player = new Tank { pos = new Vector2(600, 800), hp = 100 + (ArmorLv * 20), maxHp = 100 + (ArmorLv * 20), speed = 3.5f + (MotorLv * 0.4f), fireRate = 0.7f - (GunLv * 0.04f), color = Color.Lime };
        for (int i = 0; i < 2 + (lvl / 2); i++) enemies.Add(new Tank { pos = new Vector2(rng.Next(100, 1100), 100), hp = 50 + (lvl * 10), color = Color.Red });
        currentState = State.PLAY;
    }

    static Color GetLevelMapColor(int lvl) {
        if (lvl <= 5) return new Color(30, 55, 30, 255); // Orman
        if (lvl <= 10) return new Color(65, 50, 25, 255); // Çöl
        return new Color(25, 40, 65, 255); // Buz
    }

    static Vector2 MoveVec(float a, float h) => new Vector2(MathF.Cos(a * MathF.PI / 180) * h, MathF.Sin(a * MathF.PI / 180) * h);
    static float LerpAngle(float a, float b, float t) { float d = (b - a + 180) % 360 - 180; return a + d * t; }
    static void SaveData() => File.WriteAllText(saveFile, $"{XP}|{UnlockedMaps}|{MotorLv}|{ArmorLv}|{GunLv}|{currentLevel}");
    static void LoadData() { 
        if (File.Exists(saveFile)) { 
            var p = File.ReadAllText(saveFile).Split('|'); 
            if(p.Length >= 6) { 
                XP = int.Parse(p[0]); MotorLv = int.Parse(p[2]); ArmorLv = int.Parse(p[3]); GunLv = int.Parse(p[4]); currentLevel = int.Parse(p[5]); 
            }
        } 
    }
}