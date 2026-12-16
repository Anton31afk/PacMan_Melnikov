using PacMan_Melnikov;
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Windows.Forms;

namespace PacMan_Melnikov
{
    /// <summary>
    /// Settings
    /// </summary>
    public enum Direction { None, Up, Down, Left, Right }

    public sealed class GameSettings
    {
        public static GameSettings Instance { get; } = new GameSettings();
        public double PacSpeed { get; set; } = 5.0;
        public double GhostSpeed { get; set; } = 5.0;
        public double MusicVolume { get; set; } = 3.0;
    }
    /// <summary>
    /// Levels
    /// </summary>
    public static class Levels
    {
        private static string[][] _all;

        /// <summary>Загрузка всех уровней из папки Levels/*.txt.</summary>
        public static string[][] All
        {
            get
            {
                if (_all == null) _all = LoadAll();
                return _all;
            }
        }

        private static string[][] LoadAll()
        {
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Levels");
            var files = new List<string>();
            for (int i = 1; i <= 5; i++)
            {
                var p = Path.Combine(dir, $"level{i}.txt");
                if (File.Exists(p)) files.Add(p);
            }

            var result = new List<string[]>();
            foreach (var f in files)
            {
                var lines = File.ReadAllLines(f);
                var list = new List<string>();
                foreach (var line in lines)
                {
                    if (line.Length == 0) continue;
                    list.Add(line);
                }
                result.Add(list.ToArray());
            }

            if (result.Count == 0)
            {
                result.Add(new[]
                {
                "###################",
                "#........#........#",
                "#o##.###.#.###.##o#",
                "#.................#",
                "#.##.#.#####.#.##.#",
                "#....#...#...#....#",
                "####.###.#.###.####",
                "   #.#.......#.#   ",
                "####.#.##-##.#.####",
                "    ...#GGG#...    ",
                "####.#.#####.#.####",
                "   #.#.......#.#   ",
                "####.#.#####.#.####",
                "#........#........#",
                "#.##.###.#.###.##.#",
                "#o.#.....P.....#.o#",
                "##.#.#.#####.#.#.##",
                "#....#...#...#....#",
                "#.######.#.######.#",
                "#.................#",
                "###################"
            });
                // Если ошибка при чтении файл или его нету создается карта готовая
            }

            return result.ToArray();
        }
    }
    /// <summary>
    /// Генератор лабиринта
    /// </summary>
    public static class MazeGenerator
    {
        private static readonly Random _rng = new Random();

        public static string[] Generate(int rows = 21, int cols = 19, int seed = 0)
        {
            var rng = seed == 0 ? _rng : new Random(seed);
            var g = new char[rows, cols];

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    g[r, c] = '#';

            Carve(g, 1, 1, rows, cols, rng);

            int midR = rows / 2;
            int midC = cols / 2;
            for (int r = midR - 1; r <= midR + 1; r++)
                for (int c = midC - 1; c <= midC + 1; c++)
                    g[r, c] = ' ';
            g[midR, midC] = 'G';
            g[midR, midC - 1] = 'G';
            g[midR, midC + 1] = 'G';

            int pacR = rows - 2;
            int pacC = (cols / 2) | 1;
            if (pacC >= cols - 1) pacC = cols - 2;
            if (g[pacR, pacC] == '#') pacC = 1;
            g[pacR, pacC] = 'P';

            PlacePower(g, 1, 1);
            PlacePower(g, 1, cols - 2);
            PlacePower(g, rows - 2, 1);
            PlacePower(g, rows - 2, cols - 2);

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    if (g[r, c] == ' ') g[r, c] = '.';

            var result = new string[rows];
            for (int r = 0; r < rows; r++)
            {
                var chars = new char[cols];
                for (int c = 0; c < cols; c++) chars[c] = g[r, c];
                result[r] = new string(chars);
            }
            return result;
        }

        private static void PlacePower(char[,] g, int r, int c)
        {
            if (g[r, c] == '.') g[r, c] = 'o';
        }

        private static void Carve(char[,] g, int r, int c, int rows, int cols, Random rng)
        {
            g[r, c] = '.';
            var dirs = new[] { (0, 2), (0, -2), (2, 0), (-2, 0) };
            for (int i = dirs.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (dirs[i], dirs[j]) = (dirs[j], dirs[i]);
            }
            foreach (var (dr, dc) in dirs)
            {
                int nr = r + dr, nc = c + dc;
                if (nr > 0 && nr < rows - 1 && nc > 0 && nc < cols - 1 && g[nr, nc] == '#')
                {
                    g[r + dr / 2, c + dc / 2] = '.';
                    Carve(g, nr, nc, rows, cols, rng);
                }
            }
        }
    }
    /// <summary>
    /// Maze
    /// </summary>
    public sealed class Maze
    {
        public int Rows { get; }
        public int Cols { get; }
        public char[,] Grid { get; private set; }
        public List<(int r, int c)> Pellets { get; } = new List<(int r, int c)>();
        public List<(int r, int c)> PowerPellets { get; } = new List<(int r, int c)>();
        public (int r, int c) PacStart { get; private set; }
        public (int r, int c) GhostStart { get; private set; }
        public List<(int r, int c)> GhostStarts { get; } = new List<(int r, int c)>();

        public Maze(string[] rows)
        {
            Rows = rows.Length;
            Cols = rows[0].Length;
            Grid = new char[Rows, Cols];
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    char ch = rows[r][c];
                    Grid[r, c] = ch;
                    if (ch == '.') Pellets.Add((r, c));
                    else if (ch == 'o') PowerPellets.Add((r, c));
                    else if (ch == 'P') PacStart = (r, c);
                    else if (ch == 'G') GhostStarts.Add((r, c));
                }
            if (GhostStarts.Count > 0) GhostStart = GhostStarts[0];
        }

        public bool IsWalkable(int r, int c, bool isGhost)
        {
            if (c < 0 || c >= Cols)
            {
                if (r < 0 || r >= Rows) return false;
                int edgeC = c < 0 ? 0 : Cols - 1;
                char edgeChar = Grid[r, edgeC];
                if (edgeChar == '#' || edgeChar == '-' && !isGhost) return false;
                return true;
            }

            if (r < 0 || r >= Rows) return false;
            char ch = Grid[r, c];
            if (ch == '#') return false;
            if (ch == '-' && !isGhost) return false;
            return true;
        }

        public int RemainingDots => Pellets.Count + PowerPellets.Count;

        public void RemovePellet(int r, int c)
        {
            Pellets.Remove((r, c));
            PowerPellets.Remove((r, c));
            if (Grid[r, c] == '.' || Grid[r, c] == 'o') Grid[r, c] = ' ';
        }
    }
    /// <summary>
    /// Voice
    /// </summary>
    public sealed class SoundManager : IDisposable
    {
        private readonly SoundPlayer _music;
        private readonly SoundPlayer _siren;
        private readonly SoundPlayer _eat;
        private readonly SoundPlayer _power;
        private readonly SoundPlayer _win;
        private readonly SoundPlayer _lose;
        private bool _musicOn;

        public SoundManager()
        {
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
            string P(string f) => Path.Combine(dir, f);
            _music = LoadIfExists(P("music.wav"));
            _siren = LoadIfExists(P("siren.wav"));
            _eat = LoadIfExists(P("eat.wav"));
            _power = LoadIfExists(P("power.wav"));
            _win = LoadIfExists(P("win.wav"));
            _lose = LoadIfExists(P("lose.wav"));
        }

        private SoundPlayer LoadIfExists(string p)
        {
            if (!File.Exists(p)) return null;
            try { return new SoundPlayer(p); } catch { return null; }
        }

        public void StartMusic() { try { _music?.PlayLooping(); _musicOn = true; } catch { } }
        public void StopMusic() { try { _music?.Stop(); _musicOn = false; } catch { } }
        public void StartSiren() { try { _siren?.PlayLooping(); } catch { } }
        public void StopSiren() { try { _siren?.Stop(); } catch { } }
        public void SetMusicVolume(double v) { }

        private void Sfx(SoundPlayer sp) { try { sp?.Play(); } catch { } }
        public void Eat() => Sfx(_eat);
        public void Power() => Sfx(_power);
        public void Win() => Sfx(_win);
        public void Lose() => Sfx(_lose);

        public void Dispose() { StopMusic(); StopSiren(); }
    }
    /// <summary>
    /// PacMan
    /// </summary>
    public sealed class PacMan
    {
        public double X { get; set; }
        public double Y { get; set; }

        /// <summary>Куда реально движемся (None = стоим).</summary>
        public Direction CurrentDir { get; set; } = Direction.None;

        /// <summary>Куда хотим повернуть (нажато, но пока стена).</summary>
        public Direction DesiredDir { get; set; } = Direction.None;

        /// <summary>Куда смотрит рот (последнее реальное направление).</summary>
        public Direction Facing { get; set; } = Direction.Left;

        private double _phase;

        public void Reset(double x, double y)
        {
            X = x; Y = y;
            CurrentDir = Direction.None;
            DesiredDir = Direction.None;
            Facing = Direction.Left;
            _phase = 0;
        }

        public bool AtCenter => Math.Abs(X - Math.Round(X)) < 0.05
                             && Math.Abs(Y - Math.Round(Y)) < 0.05;

        /// <summary>Пытаемся применить нажатое направление, когда оказались в центре клетки.</summary>
        public void TryTurn(Maze maze)
        {
            if (DesiredDir == Direction.None) return;

            int r = (int)Math.Round(Y);
            int c = (int)Math.Round(X);
            var (dr, dc) = DirVec(DesiredDir);

            if (!maze.IsWalkable(r + dr, c + dc, false)) return;

            X = c;
            Y = r;
            CurrentDir = DesiredDir;
            Facing = DesiredDir;
            DesiredDir = Direction.None;
        }
        public class StylishTrackBar : TrackBar
        {
            public Color TrackColor { get; set; } = Color.FromArgb(40, 40, 60);
            public Color FillColor { get; set; } = Color.FromArgb(60, 60, 200);
            public Color ThumbColor { get; set; } = Color.FromArgb(255, 220, 0);

            public StylishTrackBar()
            {
                SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                Height = 40;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Parent?.BackColor ?? Color.Black);

                int pad = 14;
                int trackY = Height / 2;
                int trackH = 6;
                int trackX = pad;
                int trackW = Width - pad * 2;

                // фон-дорожка
                using (var trackBrush = new SolidBrush(TrackColor))
                using (var trackPath = RoundedRect(trackX, trackY - trackH / 2, trackW, trackH, trackH / 2))
                    g.FillPath(trackBrush, trackPath);

                // заполнение до ползунка
                double ratio = (double)(Value - Minimum) / Math.Max(1, Maximum - Minimum);
                int fillW = (int)(trackW * ratio);
                using (var fillBrush = new SolidBrush(FillColor))
                using (var fillPath = RoundedRect(trackX, trackY - trackH / 2, Math.Max(trackH, fillW), trackH, trackH / 2))
                    g.FillPath(fillBrush, fillPath);

                // ползунок
                int thumbSize = 20;
                int thumbX = trackX + fillW - thumbSize / 2;
                using (var thumbBrush = new SolidBrush(ThumbColor))
                using (var thumbPen = new Pen(Color.Black, 2))
                {
                    g.FillEllipse(thumbBrush, thumbX, trackY - thumbSize / 2, thumbSize, thumbSize);
                    g.DrawEllipse(thumbPen, thumbX, trackY - thumbSize / 2, thumbSize, thumbSize);
                }

                // метки (тики)
                int ticks = TickFrequency > 0 ? (Maximum - Minimum) / TickFrequency : 5;
                if (ticks > 0 && ticks <= 10)
                {
                    using var tickPen = new Pen(Color.FromArgb(80, 80, 100), 1);
                    for (int i = 0; i <= ticks; i++)
                    {
                        int tx = trackX + (int)(trackW * (double)i / ticks);
                        g.DrawLine(tickPen, tx, trackY + trackH / 2 + 3, tx, trackY + trackH / 2 + 7);
                    }
                }
            }

            private static System.Drawing.Drawing2D.GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
            {
                var path = new System.Drawing.Drawing2D.GraphicsPath();
                float d = r * 2;
                path.AddArc(x, y, d, d, 180, 90);
                path.AddArc(x + w - d, y, d, d, 270, 90);
                path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
                path.AddArc(x, y + h - d, d, d, 90, 90);
                path.CloseFigure();
                return path;
            }
        }
        private int AddSlider(Control parent, string label, int min, int max, int val, int x, int y, out TrackBar tb)
        {
            // подпись
            parent.Controls.Add(new Label
            {
                Text = label,
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 12),
                AutoSize = true,
                Location = new Point(x, y)
            });
            y += 26;

            // стилизованный слайдер
            var s = new StylishTrackBar
            {
                Minimum = min,
                Maximum = max,
                Value = val,
                TickFrequency = Math.Max(1, (max - min) / 5),
                Location = new Point(x, y),
                Size = new Size(460, 44)          // шире и выше
            };
            parent.Controls.Add(s);

            tb = s;
            return y + 52;
        }
        /// <summary>Движение с прижатием к центру клетки.</summary>
        public void Move(Maze maze, double speed, double dt)
        {
            if (CurrentDir == Direction.None && DesiredDir == Direction.None) return;

            double dist = speed * dt;
            if (dist <= 0) return;

            // Если стоим (CurrentDir == None), но есть желание — пробуем тронуться
            if (CurrentDir == Direction.None)
            {
                TryTurn(maze);
                if (CurrentDir == Direction.None) return;
            }

            var (dr, dc) = DirVec(CurrentDir);
            int r = (int)Math.Round(Y);
            int c = (int)Math.Round(X);

            // Если впереди стена — прижимаемся к центру, пробуем DesiredDir, и выходим
            if (!maze.IsWalkable(r + dr, c + dc, false))
            {
                X = c;
                Y = r;

                // Пробуем повернуть в желаемом направлении прямо сейчас
                TryTurn(maze);

                // Если и после этого не можем ехать — стоим
                if (CurrentDir == Direction.None) return;
                var (ndr, ndc) = DirVec(CurrentDir);
                if (!maze.IsWalkable(r + ndr, c + ndc, false)) return;

                // Двигаемся в новом направлении
                dr = ndr; dc = ndc;
            }

            X += dc * dist;
            Y += dr * dist;

            if (dr != 0) X = c;
            if (dc != 0) Y = r;
        }
        public void Draw(Graphics g, float cell)
        {
            _phase += 0.25;
            double mouth = 15 + Math.Sin(_phase) * 15;

            float cx = (float)(X * cell + cell / 2);
            float cy = (float)(Y * cell + cell / 2);
            float R = cell * 0.36f;

            Direction dir = CurrentDir != Direction.None ? CurrentDir : Facing;
            float baseAngle;
            switch (dir)
            {
                case Direction.Right: baseAngle = 0; break;
                case Direction.Down: baseAngle = 90; break;
                case Direction.Left: baseAngle = 180; break;
                case Direction.Up: baseAngle = 270; break;
                default: baseAngle = 180; break;
            }

            using (var brush = new SolidBrush(Color.FromArgb(255, 220, 0)))
            using (var pen = new Pen(Color.Black, 1))
            {
                var rect = new RectangleF(cx - R, cy - R, R * 2, R * 2);
                g.FillPie(brush, rect.X, rect.Y, rect.Width, rect.Height,
                          baseAngle + (float)mouth, 360f - (float)mouth * 2);
                g.DrawPie(pen, rect.X, rect.Y, rect.Width, rect.Height,
                          baseAngle + (float)mouth, 360f - (float)mouth * 2);
            }
        }

        public static (int dr, int dc) DirVec(Direction d)
        {
            switch (d)
            {
                case Direction.Up: return (-1, 0);
                case Direction.Down: return (1, 0);
                case Direction.Left: return (0, -1);
                case Direction.Right: return (0, 1);
                default: return (0, 0);
            }
        }
    }    /// <summary>
         /// Ghosts
         /// </summary>
    public enum GhostType { Chaser, Ambusher, Wanderer }

    public static class GhostAI
    {
        private static readonly Random _rng = new();

        public static Direction Choose(GhostType type, Maze maze, int r, int c, Direction cur, (int r, int c) pac)
        {
            var opts = new List<(Direction d, int dr, int dc)>();
            foreach (Direction d in new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right })
            {
                if (d == Opp(cur)) continue;
                var (dr, dc) = PacMan.DirVec(d);
                if (maze.IsWalkable(r + dr, c + dc, true)) opts.Add((d, dr, dc));
            }
            if (opts.Count == 0)
            {
                var back = Opp(cur);
                var (dr, dc) = PacMan.DirVec(back);
                return maze.IsWalkable(r + dr, c + dc, true) ? back : Direction.None;
            }

            switch (type)
            {
                case GhostType.Chaser: return Closest(opts, pac.r, pac.c, r, c);
                case GhostType.Ambusher:
                    return Closest(opts, pac.r + (pac.r - r), pac.c + (pac.c - c), r, c);
                default:
                    var straight = opts.FindIndex(o => o.d == cur);
                    if (straight >= 0 && _rng.NextDouble() < 0.6) return opts[straight].d;
                    return opts[_rng.Next(opts.Count)].d;
            }
        }

        private static Direction Closest(List<(Direction d, int dr, int dc)> opts, int tr, int tc, int r, int c)
        {
            double best = double.MaxValue; Direction pick = opts[0].d;
            foreach (var o in opts)
            {
                double dist = Math.Abs((r + o.dr) - tr) + Math.Abs((c + o.dc) - tc);
                if (dist < best) { best = dist; pick = o.d; }
            }
            return pick;
        }

        public static Direction Opp(Direction d) => d switch
        {
            Direction.Up => Direction.Down,
            Direction.Down => Direction.Up,
            Direction.Left => Direction.Right,
            Direction.Right => Direction.Left,
            _ => Direction.None
        };
    }

    public sealed class Ghost
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Direction Dir { get; set; } = Direction.Left;
        public GhostType Type { get; set; }
        public bool Frightened { get; set; }
        public double FrightenedTimeLeft { get; set; }
        public bool Eaten { get; set; }
        public Color NormalColor { get; set; }

        public void Reset(double x, double y)
        {
            X = x; Y = y;
            Dir = Direction.Left; Frightened = false; Eaten = false;
        }

        public void Move(Maze maze, double speed, double dt, (int r, int c) pacCell)
        {

            if (Eaten)
            {
                var gs = maze.GhostStart;
                X = gs.c; Y = gs.r;
                Eaten = false; Frightened = false; Dir = Direction.Right;
                return;
            }

            bool atCenter = Math.Abs(X - Math.Round(X)) < 0.05 && Math.Abs(Y - Math.Round(Y)) < 0.05;
            if (atCenter)
            {
                int r = (int)Math.Round(Y), c = (int)Math.Round(X);
                X = c; Y = r;

                if (Frightened)
                {
                    var opts = new List<(Direction d, int dr, int dc)>();
                    foreach (Direction d in new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right })
                    {
                        if (d == GhostAI.Opp(Dir)) continue;
                        var (dr, dc) = PacMan.DirVec(d);
                        if (maze.IsWalkable(r + dr, c + dc, true)) opts.Add((d, dr, dc));
                    }
                    if (opts.Count > 0) Dir = opts[new Random().Next(opts.Count)].d;
                }
                else
                {
                    var d = GhostAI.Choose(Type, maze, r, c, Dir, pacCell);
                    if (d != Direction.None) Dir = d;
                }
            }

            double dist = speed * dt;
            var (drr, dcc) = PacMan.DirVec(Dir);
            int rr = (int)Math.Round(Y), cc = (int)Math.Round(X);
            if (maze.IsWalkable(rr + drr, cc + dcc, true))
            {
                X += dcc * dist; Y += drr * dist;
                if (X < -0.5) X += maze.Cols;
                if (X > maze.Cols - 0.5) X -= maze.Cols;
            }
            else { X = Math.Round(X); Y = Math.Round(Y); }
        }

        public void Draw(Graphics g, float cell)
        {
            float cx = (float)(X * cell + cell / 2);
            float cy = (float)(Y * cell + cell / 2);
            float r = cell * 0.36f;

            if (!Eaten)
            {
                Color c;
                if (Frightened)
                {
                    if (FrightenedTimeLeft < 2.0 && ((int)(FrightenedTimeLeft * 6) % 2 == 0))
                        c = Color.White;
                    else
                        c = Color.FromArgb(33, 33, 222);
                }
                else c = NormalColor;

                using var b = new SolidBrush(c);
                using var p = new Pen(Color.Black, 1);
                g.FillPie(b, cx - r, cy - r, r * 2, r * 2, 180, 180);
                g.DrawPie(p, cx - r, cy - r, r * 2, r * 2, 180, 180);
                g.FillRectangle(b, cx - r, cy, r * 2, r * 0.7f);
                float w = r * 2f / 3f;
                for (int i = 0; i < 3; i++)
                {
                    var tri = new PointF[]
                    {
                        new PointF(cx - r + i * w, cy + r * 0.7f),
                        new PointF(cx - r + i * w + w / 2, cy + r * 0.4f),
                        new PointF(cx - r + (i + 1) * w, cy + r * 0.7f)
                    };
                    g.FillPolygon(b, tri);
                }
            }

            using var white = new SolidBrush(Color.White);
            using var black = new SolidBrush(Color.Black);
            float eyeW = r * 0.5f, eyeH = r * 0.6f;
            g.FillEllipse(white, cx - r * 0.6f, cy - r * 0.5f, eyeW, eyeH);
            g.FillEllipse(white, cx + r * 0.1f, cy - r * 0.5f, eyeW, eyeH);

            float dx = 0, dy = 0;
            switch (Dir)
            {
                case Direction.Left: dx = -r * 0.2f; break;
                case Direction.Right: dx = r * 0.2f; break;
                case Direction.Up: dy = -r * 0.2f; break;
                case Direction.Down: dy = r * 0.2f; break;
            }
            g.FillEllipse(black, cx - r * 0.4f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
            g.FillEllipse(black, cx + r * 0.3f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
        }
    }
    /// <summary>
    /// Engine
    /// </summary>
    public sealed class GameEngine : IDisposable
    {
        public bool PacMoving { get; set; } = false;
        public bool IsPaused { get; set; } = false;
        public bool EndlessMode { get; set; } = false;
        public const float Cell = 28f;
        public double PacX => _pac?.X ?? 0;
        public double PacY => _pac?.Y ?? 0;
        public int WorldW => (_maze != null ? _maze.Cols : 19) * (int)Cell;
        public int WorldH => (_maze != null ? _maze.Rows : 21) * (int)Cell;
        private readonly GameSettings _settings = GameSettings.Instance;
        public SoundManager Sound { get; } = new();

        private Maze _maze;
        private int _levelIndex, _score, _lives = 3;
        private PacMan _pac;
        private readonly List<Ghost> _ghosts = new();

        private double _powerPulse;
        private double _lastTick;
        private bool _isRunning;

        public event Action<int> ScoreChanged;
        public event Action<int> LivesChanged;
        public event Action<int> LevelChanged;
        public event Action<int> GameOver;
        public event Action<int> GameWon;
        public event Action GameStarted;
        public event Action RepaintRequested;

        public bool IsRunning => _isRunning;

        public void SetDirection(Direction d)
        {
            if (_pac == null || _maze == null) return;

            _pac.DesiredDir = d;

            int r = (int)Math.Round(_pac.Y);
            int c = (int)Math.Round(_pac.X);
            var (dr, dc) = PacMan.DirVec(d);

            // Если прямо сейчас можно ехать — переключаемся мгновенно
            if (_maze.IsWalkable(r + dr, c + dc, false))
            {
                _pac.CurrentDir = d;
                _pac.Facing = d;
            }
        }
        public void StopPac()
        {
            if (_pac == null) return;
            _pac.CurrentDir = Direction.None;
            _pac.DesiredDir = Direction.None;
        }

        public void Start()
        {
            _score = 0; _lives = 3; _levelIndex = 0;
            ScoreChanged?.Invoke(_score);
            LivesChanged?.Invoke(_lives);
            LevelChanged?.Invoke(_levelIndex + 1);
            LoadLevel(_levelIndex);
            _isRunning = true;               
            _lastTick = Environment.TickCount / 1000.0;
            Sound.StartMusic();
            GameStarted?.Invoke();
        }
        public void Pause()
        {
            IsPaused = true;
            Sound.StopMusic();
        }

        public void Resume()
        {
            IsPaused = false;
            Sound.StartMusic();
            _lastTick = Environment.TickCount / 1000.0; 
        }

        public void StopGame()
        {
            _isRunning = false;
            IsPaused = false;
            Sound.StopMusic();
        }

        private void LoadLevel(int idx)
        {
            _ghosts.Clear();
            _powerPulse = 0;

            string[] rows;
            if (EndlessMode)
            {
                rows = MazeGenerator.Generate(43, 39);   // 42 строки × 38 столбцов (в 2 раза больше)
            }
            else if (idx < Levels.All.Length)
            {
                rows = Levels.All[idx];                  // 21×19 из txt
            }
            else
            {
                rows = MazeGenerator.Generate(21, 19);
            }

            _maze = new Maze(rows);

            _pac = new PacMan();
            _pac.Reset(_maze.PacStart.c, _maze.PacStart.r);

            var types = new[] { GhostType.Chaser, GhostType.Ambusher, GhostType.Wanderer };
            var colors = new[]
            {
                Color.FromArgb(255, 0, 0),
                Color.FromArgb(255, 184, 255),
                Color.FromArgb(255, 184, 82)
            };
            for (int i = 0; i < 3; i++)
            {
                var g = new Ghost { Type = types[i], NormalColor = colors[i] };
                var s = _maze.GhostStarts[i % _maze.GhostStarts.Count];
                g.Reset(s.c, s.r);
                _ghosts.Add(g);
            }
        }

        public void Tick()
        {

            if (!_isRunning || IsPaused) return;
            if (_maze == null || _pac == null) return;

            double now = Environment.TickCount / 1000.0;
            double dt = _lastTick == 0 ? 0.016 : Math.Min(0.05, now - _lastTick);
            _lastTick = now;
            if (PacMoving)
                _pac.Move(_maze, _settings.PacSpeed, dt);
            _pac.TryTurn(_maze);
            _pac.Move(_maze, _settings.PacSpeed, dt);

            int pr = (int)Math.Round(_pac.Y);
            int pc = (int)Math.Round(_pac.X);

            if (Math.Abs(_pac.X - pc) < 0.3 && Math.Abs(_pac.Y - pr) < 0.3)
            {
                char ch = _maze.Grid[pr, pc];
                if (ch == '.')
                {
                    _maze.RemovePellet(pr, pc);
                    _score += 10;
                    ScoreChanged?.Invoke(_score);
                    Sound.Eat();
                }
                else if (ch == 'o')
                {
                    _maze.RemovePellet(pr, pc);
                    _score += 50;
                    ScoreChanged?.Invoke(_score);
                    Sound.Power();
                    foreach (var g in _ghosts)
                    {
                        g.Frightened = true;
                        g.FrightenedTimeLeft = 7.0;
                    }
                }
            }
            if (PacMoving)
            {
                _pac.TryTurn(_maze);
                _pac.Move(_maze, _settings.PacSpeed, dt);
            }

            var pacCell = ((int)Math.Round(_pac.Y), (int)Math.Round(_pac.X));
            foreach (var g in _ghosts)
            {
                if (g.Frightened)
                {
                    g.FrightenedTimeLeft -= dt;
                    if (g.FrightenedTimeLeft <= 0) g.Frightened = false;
                }
                g.Move(_maze, _settings.GhostSpeed, dt, pacCell);

                if (Math.Abs(g.X - _pac.X) < 0.6 && Math.Abs(g.Y - _pac.Y) < 0.6)
                {
                    if (g.Frightened && !g.Eaten)
                    {
                        g.Eaten = true;
                        _score += 200;
                        ScoreChanged?.Invoke(_score);
                    }
                    else if (!g.Eaten)
                    {
                        _lives--;
                        LivesChanged?.Invoke(_lives);
                        Sound.Lose();
                        if (_lives <= 0) { EndGame(); return; }
                        _pac.Reset(_maze.PacStart.c, _maze.PacStart.r);
                        foreach (var gg in _ghosts)
                        {
                            var s = _maze.GhostStarts[0];
                            gg.Reset(s.c, s.r);
                        }
                    }
                }
            }

            if (_maze.RemainingDots == 0)
            {
                _levelIndex++;
                LevelChanged?.Invoke(_levelIndex + 1);
                LoadLevel(_levelIndex);

                if (!EndlessMode && _levelIndex >= Levels.All.Length)
                {
                    _isRunning = false;
                    Sound.StopMusic();
                    Sound.Win();
                    GameWon?.Invoke(_score);
                    return;
                }
            }

            RepaintRequested?.Invoke();
        }

        private void EndGame()
        {
            _isRunning = false;
            Sound.StopMusic();
            Sound.Lose();
            GameOver?.Invoke(_score);
        }

        public void Draw(Graphics g)
        {
            if (_maze == null) return;

            g.Clear(Color.Black);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var wallFill = new SolidBrush(Color.FromArgb(25, 25, 166));
            using var wallStroke = new Pen(Color.FromArgb(33, 33, 222), 2);
            for (int r = 0; r < _maze.Rows; r++)
                for (int c = 0; c < _maze.Cols; c++)
                {
                    char ch = _maze.Grid[r, c];
                    if (ch == '#')
                    {
                        var rect = new RectangleF(c * Cell, r * Cell, Cell, Cell);
                        g.FillRectangle(wallFill, rect);
                        g.DrawRectangle(wallStroke, rect.X, rect.Y, rect.Width, rect.Height);
                    }
                    else if (ch == '-')
                    {
                        using var door = new SolidBrush(Color.FromArgb(255, 184, 255));
                        g.FillRectangle(door, c * Cell, r * Cell + Cell / 2 - 1.5f, Cell, 3);
                    }
                }

            using var dotBrush = new SolidBrush(Color.FromArgb(255, 229, 180));
            _powerPulse += 0.15;
            float powerSize = 10 + (float)Math.Sin(_powerPulse) * 2f;

            foreach (var (r, c) in _maze.Pellets)
                g.FillEllipse(dotBrush, c * Cell + Cell / 2 - 2, r * Cell + Cell / 2 - 2, 4, 4);

            foreach (var (r, c) in _maze.PowerPellets)
                g.FillEllipse(dotBrush, c * Cell + Cell / 2 - powerSize / 2, r * Cell + Cell / 2 - powerSize / 2, powerSize, powerSize);

            foreach (var gh in _ghosts) gh.Draw(g, Cell);
            _pac.Draw(g, Cell);
        }

        public void Dispose() { Sound.Dispose(); }
    }
    /// <summary>
    /// Form
    /// </summary>
    public class GameForm : Form
    {
        private Direction _heldDir = Direction.None;
        private Panel _hud;
        private Panel _pauseOverlay;
        private Button _pauseResumeBtn, _pauseMenuBtn, _pauseExitBtn;
        private const int CanvasW = 580;
        private const int CanvasH = 640;
        private const int HudW = 150;
        private Panel _canvas;
        private Label _scoreValue, _livesValue, _levelValue;
        private Panel _overlay;
        private Label _overlayTitle, _overlayHint;
        private TrackBar _pacSpeed, _ghostSpeed, _volume;
        private Button _startBtn, _restartBtn;
        private System.Windows.Forms.Timer _timer;

        private GameEngine _engine;
        private readonly BufferedGraphicsContext _bgContext = BufferedGraphicsManager.Current;
        private BufferedGraphics _bg;
        public class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }
        public GameForm()
        {

            Text = "Pac-Man";
            BackColor = Color.Black;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;
            KeyPreview = true;
            KeyDown += GameForm_KeyDown;
            KeyUp += GameForm_KeyUp;
            try
            {
                var icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "PacMan.ico");
                if (File.Exists(icoPath))
                    Icon = new Icon(icoPath);
            }
            catch { /* игнорируем, если не удалось */ }

            BuildUi();

            _engine = new GameEngine();
            _engine.ScoreChanged += v => _scoreValue.Text = v.ToString();
            _engine.LivesChanged += v => _livesValue.Text = v.ToString();
            _engine.LevelChanged += v =>
            {
                if (_engine.EndlessMode)
                    _levelValue.Text = "∞";     // всегда бесконечность
                else
                    _levelValue.Text = v.ToString();   // 1..5
            };
            _engine.GameOver += OnGameOver;
            _engine.GameWon += OnGameWon;
            _engine.GameStarted += () => _overlay.Visible = false;
            _engine.RepaintRequested += () => _canvas.Invalidate();

            _canvas.Paint += Canvas_Paint;

            _timer = new System.Windows.Forms.Timer { Interval = 16 };
            _timer.Tick += (s, e) => _engine.Tick();
            _timer.Start();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _engine.Dispose();
            _bg?.Dispose();
            base.OnFormClosing(e);
        }

        private void BuildUi()
        {
            _canvas = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Color.Black };
            _canvas.Paint += Canvas_Paint;
            Controls.Add(_canvas);
            _hud = new Panel
            {
                Dock = DockStyle.Right,
                Width = HudW,
                BackColor = Color.FromArgb(180, 0, 0, 0)
            };
            Controls.Add(_hud);
            _hud.BringToFront();
            _hud.Visible = false;

            int y = 16;
            _hud.Controls.Add(MakeLabel("СЧЁТ", 10, y)); y += 24;
            _scoreValue = MakeValue("0", 10, y); _hud.Controls.Add(_scoreValue); y += 52;

            _hud.Controls.Add(MakeLabel("ЖИЗНИ", 10, y)); y += 24;
            _livesValue = MakeValue("3", 10, y); _hud.Controls.Add(_livesValue); y += 52;

            _hud.Controls.Add(MakeLabel("УРОВЕНЬ", 10, y)); y += 24;
            _levelValue = MakeValue("", 10, y); _hud.Controls.Add(_levelValue);

            _overlay = new Panel
            {
                Dock = DockStyle.Fill,               // на весь экран
                BackColor = Color.FromArgb(230, 0, 0, 0)
            };

            Controls.Add(_overlay);
            _overlay.BringToFront();
            Controls.Add(_overlay);
            _overlay.BringToFront();

            var center = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _overlay.Controls.Add(center);
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _overlay.Controls.Add(center);

            var stack = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 480,                                  // было 340
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.None
            };
            center.Controls.Add(stack, 0, 0);

            _overlayTitle = new Label
            {
                Text = "PAC-MAN",
                ForeColor = Color.Yellow,
                Font = new Font("Segoe UI", 48, FontStyle.Bold),   // было 34
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(480, 80),
                Location = new Point(0, 0)
            };
            stack.Controls.Add(_overlayTitle);

            _overlayHint = new Label
            {
                Text = "Стрелки / WASD — движение",
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 14),                   // было 12
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(480, 40),
                Location = new Point(0, 90)
            };
            stack.Controls.Add(_overlayHint);

            y = 150;
            y = AddSlider(stack, "Скорость Пакмана", 3, 10, 6, 0, y, out _pacSpeed);
            y = AddSlider(stack, "Скорость призраков", 2, 9, 5, 0, y, out _ghostSpeed);
            y = AddSlider(stack, "Громкость музыки", 0, 10, 5, 0, y, out _volume);
            y += 10;

            stack.Controls.Add(new Label
            {
                Text = "Режим:",
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 12),
                AutoSize = true,
                Location = new Point(0, y)
            });
            y += 28;

            var campaignBtn = new Button
            {
                Text = "5 уровней",
                Size = new Size(235, 48),
                Location = new Point(0, y),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            campaignBtn.Click += (s, e) => { _engine.EndlessMode = false; StartGame(); };
            stack.Controls.Add(campaignBtn);

            var endlessBtn = new Button
            {
                Text = "Бесконечный",
                Size = new Size(235, 48),
                Location = new Point(245, y),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            endlessBtn.Click += (s, e) => { _engine.EndlessMode = true; StartGame(); };
            stack.Controls.Add(endlessBtn);
            y += 60;

            _startBtn = new Button
            {
                Text = "НАЧАТЬ ИГРУ",
                Size = new Size(480, 52),
                Location = new Point(0, y),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 166),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Visible = false
            };
            _startBtn.Click += StartClick;
            stack.Controls.Add(_startBtn);
            y += 60;

            _restartBtn = new Button
            {
                Text = "ЗАНОВО",
                Size = new Size(480, 52),
                Location = new Point(0, y),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 166),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Visible = false
            };
            _restartBtn.Click += StartClick;
            stack.Controls.Add(_restartBtn);
            y += 60;

            var exitBtn = new Button
            {
                Text = "ВЫХОД",
                Size = new Size(480, 52),
                Location = new Point(0, y),
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                BackColor = Color.FromArgb(120, 20, 20),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            exitBtn.Click += (s, e) => Close();
            stack.Controls.Add(exitBtn);
            y += 60;

            stack.Height = y;
            _pauseOverlay = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(200, 0, 0, 0),
                Visible = false
            };
            Controls.Add(_pauseOverlay);
            _pauseOverlay.BringToFront();

            var pauseCenter = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                BackColor = Color.Transparent
            };
            pauseCenter.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            pauseCenter.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _pauseOverlay.Controls.Add(pauseCenter);

            var pauseStack = new Panel
            {
                Width = 340,
                Height = 240,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.None
            };
            pauseCenter.Controls.Add(pauseStack, 0, 0);

            pauseStack.Controls.Add(new Label
            {
                Text = "ПАУЗА",
                ForeColor = Color.Yellow,
                Font = new Font("Segoe UI", 28, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(340, 60),
                Location = new Point(0, 0)
            });

            _pauseResumeBtn = new Button
            {
                Text = "ПРОДОЛЖИТЬ",
                Size = new Size(340, 40),
                Location = new Point(0, 70),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 166),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseResumeBtn.Click += (s, e) => TogglePause();
            pauseStack.Controls.Add(_pauseResumeBtn);

            _pauseMenuBtn = new Button
            {
                Text = "В МЕНЮ",
                Size = new Size(340, 40),
                Location = new Point(0, 118),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseMenuBtn.Click += (s, e) => ReturnToMenu();
            pauseStack.Controls.Add(_pauseMenuBtn);

            _pauseExitBtn = new Button
            {
                Text = "ВЫХОД",
                Size = new Size(340, 40),
                Location = new Point(0, 166),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(120, 20, 20),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseExitBtn.Click += (s, e) => Close();
            pauseStack.Controls.Add(_pauseExitBtn);
        }

        private Label MakeLabel(string t, int x, int y) => new Label
        {
            Text = t,
            ForeColor = Color.Yellow,
            Font = new Font("Segoe UI", 12, FontStyle.Regular),
            Location = new Point(x, y),
            AutoSize = true
        };

        private Label MakeValue(string t, int x, int y) => new Label
        {
            Text = t,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 24, FontStyle.Bold),
            Location = new Point(x, y),
            AutoSize = true
        };

        private int AddSlider(Control parent, string label, int min, int max, int val, int x, int y, out TrackBar tb)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10),
                Location = new Point(x, y),
                AutoSize = true
            });
            y += 22;

            tb = new TrackBar
            {
                Minimum = min,
                Maximum = max,
                Value = val,
                TickFrequency = (max - min) / 5,
                Location = new Point(x, y),
                Size = new Size(340, 36)
            };
            parent.Controls.Add(tb);
            return y + 40;
        }

        private void StartClick(object sender, EventArgs e) => StartGame();
        private void TogglePause()
        {
            if (_engine == null || !_engine.IsRunning) return;

            if (!_engine.IsPaused)
            {
                _engine.Pause();
                _pauseOverlay.Visible = true;
                _pauseOverlay.BringToFront();
            }
            else
            {
                _engine.Resume();
                _pauseOverlay.Visible = false;
            }

            ActiveControl = null;
            Focus();
        }

        private void ReturnToMenu()
        {
            _hud.Visible = true;
            if (_engine == null) return;

            _engine.Resume();
            _engine.StopGame();

            _pauseOverlay.Visible = false;
            _overlay.Visible = true;
            _overlay.BringToFront();

            _startBtn.Visible = false;
            _restartBtn.Visible = false;

            _scoreValue.Text = "0"; 
            _livesValue.Text = "3"; 
            _levelValue.Text = "";   // в меню уровень пустой
            _hud.Visible = false; //в меню скрыть панель
            ActiveControl = null;
            Focus();
        }
        private void StartGame()
        {
            GameSettings.Instance.PacSpeed = _pacSpeed.Value;
            GameSettings.Instance.GhostSpeed = _ghostSpeed.Value;
            GameSettings.Instance.MusicVolume = _volume.Value / 10.0;
            _engine.Sound.SetMusicVolume(_volume.Value / 10.0);

            _overlay.Visible = false;
            _engine.Start();
            _canvas.Invalidate();
            _hud.Visible = true;
            _scoreValue.Text = "0";
            _livesValue.Text = "3";
            _levelValue.Text = _engine.EndlessMode ? "∞" : "1";

            ActiveControl = null;
            Focus();

        }
        private void OnGameOver(int score)
        {
            _hud.Visible = true;   // показать HUD с итоговым счётом
            _pauseOverlay.Visible = false;
            _pauseOverlay.Visible = false;
            _overlayTitle.Text = "ИГРА ОКОНЧЕНА";
            _overlayHint.Text = $"Счёт: {score}\nНажмите «Заново»";
            _overlay.Visible = true;
            _overlay.BringToFront();
            _startBtn.Visible = false;
            _restartBtn.Visible = true;
        }

        private void OnGameWon(int score)
        {
            _pauseOverlay.Visible = false;
            _overlayTitle.Text = "ПОБЕДА!";
            _overlayHint.Text = $"Все уровни пройдены!\n Ваш счёт: {score}";
            _overlay.Visible = true;
            _overlay.BringToFront();
            _startBtn.Visible = false;
            _restartBtn.Visible = true;
        }

        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.ResetTransform();
            g.Clear(Color.Black);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

            if (_engine == null) return;
            if (_canvas.ClientSize.Width <= 0 || _canvas.ClientSize.Height <= 0) return;

            float worldW = _engine.WorldW;
            float worldH = _engine.WorldH;

            // Учитываем HUD справа
            float hudW = _hud != null && _hud.Visible ? _hud.Width : 0f;
            float availW = _canvas.ClientSize.Width - hudW;
            float availH = _canvas.ClientSize.Height;
            if (availW <= 0 || availH <= 0) return;

            // Одинаково для 5 уровней и бесконечного: вписываем всю карту целиком
            float sx = availW / worldW;
            float sy = availH / worldH;
            float s = Math.Min(sx, sy);

            float ox = (availW - worldW * s) / 2f;
            float oy = (availH - worldH * s) / 2f;

            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);

            _engine.Draw(g);

            g.ResetTransform();
        }

        private void GameForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                if (_overlay.Visible) return;
                if (_engine != null && _engine.IsRunning) TogglePause();
                return;
            }

            if (_engine == null || !_engine.IsRunning || _engine.IsPaused) return;

            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.A: _engine.SetDirection(Direction.Left); e.Handled = true; break;
                case Keys.Right: case Keys.D: _engine.SetDirection(Direction.Right); e.Handled = true; break;
                case Keys.Up: case Keys.W: _engine.SetDirection(Direction.Up); e.Handled = true; break;
                case Keys.Down: case Keys.S: _engine.SetDirection(Direction.Down); e.Handled = true; break;
            }
        }

        private void GameForm_KeyUp(object sender, KeyEventArgs e)
        {
            if (_engine == null) return;

            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.A ||
                e.KeyCode == Keys.Right || e.KeyCode == Keys.D ||
                e.KeyCode == Keys.Up || e.KeyCode == Keys.W ||
                e.KeyCode == Keys.Down || e.KeyCode == Keys.S)
            {
                _engine.StopPac();
            }
        }
    }
}