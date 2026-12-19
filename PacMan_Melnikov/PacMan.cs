using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace PacMan_Melnikov
{
    /// <summary>Направление движения игрока или призрака.</summary>
    public enum Direction { None, Up, Down, Left, Right }

    /// <summary>Хранилище рекордов: загрузка, добавление и очистка файла records.txt.</summary>
    public static class Records
    {
        private const int MaxRecords = 5;
        private static string FilePath =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "records.txt");

        /// <summary>Загружает список рекордов из файла (отсортированный по убыванию).</summary>
        public static List<int> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<int>();
                var lines = File.ReadAllLines(FilePath);
                var list = new List<int>();
                foreach (var line in lines)
                    if (int.TryParse(line.Trim(), out int v) && v > 0)
                        list.Add(v);
                list.Sort();
                list.Reverse();
                if (list.Count > MaxRecords) list.RemoveRange(MaxRecords, list.Count - MaxRecords);
                return list;
            }
            catch { return new List<int>(); }
        }

        /// <summary>Добавляет новый рекорд и сохраняет топ-5 в файл.</summary>
        public static void Add(int score)
        {
            if (score <= 0) return;
            var list = Load();
            list.Add(score);
            list.Sort();
            list.Reverse();
            if (list.Count > MaxRecords) list.RemoveRange(MaxRecords, list.Count - MaxRecords);
            try { File.WriteAllLines(FilePath, list.ConvertAll(x => x.ToString())); }
            catch { }
        }

        /// <summary>Удаляет файл рекордов.</summary>
        public static void Clear()
        {
            try { if (File.Exists(FilePath)) File.Delete(FilePath); } catch { }
        }
    }

    /// <summary>Глобальные настройки игры: скорости и громкость.</summary>
    public sealed class GameSettings
    {
        public static GameSettings Instance { get; } = new GameSettings();
        public double PacSpeed { get; set; } = 6.0;
        public double GhostSpeed { get; set; } = 5.0;
        public double MusicVolume { get; set; } = 0.6;
    }

    /// <summary>Загрузка уровней из папки Levels или генерация лабиринта по умолчанию.</summary>
    public static class Levels
    {
        private static string[][] _all;
        public static string[][] All => _all ?? (_all = LoadAll());

        /// <summary>Читает файлы level1.txt..level5.txt и возвращает массив уровней.</summary>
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
                    if (line.Length > 0) list.Add(line);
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
            }
            return result.ToArray();
        }
    }

    /// <summary>Генератор случайных лабиринтов (алгоритм "карвинга").</summary>
    public static class MazeGenerator
    {
        private static readonly Random _rng = new Random();

        /// <summary>Генерирует лабиринт заданного размера с призраками, Пакманом и бонусами.</summary>
        public static string[] Generate(int rows = 21, int cols = 19, int seed = 0)
        {
            var rng = seed == 0 ? _rng : new Random(seed);
            var g = new char[rows, cols];
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                    g[r, c] = '#';

            Carve(g, 1, 1, rows, cols, rng);

            int midR = rows / 2, midC = cols / 2;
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

            PlaceRandomPickup(g, rows, cols, 'o', rng, 2);
            PlaceRandomPickup(g, rows, cols, 'C', rng, 2);
            PlaceRandomPickup(g, rows, cols, 'H', rng, 2);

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

        /// <summary>Ставит усиливающую таблетку в указанную клетку, если она свободна.</summary>
        private static void PlacePower(char[,] g, int r, int c)
        {
            if (g[r, c] == '.') g[r, c] = 'o';
        }

        /// <summary>Случайно размещает несколько бонусов заданного типа.</summary>
        private static void PlaceRandomPickup(char[,] g, int rows, int cols, char symbol, Random rng, int count)
        {
            int tries = 0, placed = 0;
            while (placed < count && tries < 1000)
            {
                tries++;
                int r = rng.Next(1, rows - 1);
                int c = rng.Next(1, cols - 1);
                if (g[r, c] == '.') { g[r, c] = symbol; placed++; }
            }
        }

        /// <summary>Рекурсивно прорубает проходы в лабиринте.</summary>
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

    /// <summary>Модель лабиринта: хранит сетку, пеллеты, призраков, порталы и стартовые позиции.</summary>
    public sealed class Maze
    {
        public int Rows { get; }
        public int Cols { get; }
        public char[,] Grid { get; private set; }
        public List<(int r, int c)> Pellets { get; } = new List<(int r, int c)>();
        public List<(int r, int c)> PowerPellets { get; } = new List<(int r, int c)>();
        public List<(int r, int c)> Cherries { get; } = new List<(int r, int c)>();
        public List<(int r, int c)> Hearts { get; } = new List<(int r, int c)>();
        public (int r, int c) PacStart { get; private set; }
        public (int r, int c) GhostStart { get; private set; }
        public List<(int r, int c)> GhostStarts { get; } = new List<(int r, int c)>();
        public (int r, int c) LeftPortal { get; private set; } = (-1, -1);
        public (int r, int c) RightPortal { get; private set; } = (-1, -1);

        /// <summary>Парсит строки уровня и заполняет все коллекции.</summary>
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
                    else if (ch == 'C') Cherries.Add((r, c));
                    else if (ch == 'H') Hearts.Add((r, c));
                    else if (ch == 'P') PacStart = (r, c);
                    else if (ch == 'G') GhostStarts.Add((r, c));
                }
            if (GhostStarts.Count > 0) GhostStart = GhostStarts[0];

            EnsureExtraPickups();
            FindPortals();
        }

        /// <summary>Находит левый и правый порталы по краям лабиринта.</summary>
        private void FindPortals()
        {
            int midRow = Rows / 2;
            for (int r = midRow; r >= 0; r--)
            {
                if (IsWalkable(r, 0, false)) { LeftPortal = (r, 0); break; }
                if (r - 1 >= 0 && IsWalkable(r - 1, 0, false)) { LeftPortal = (r - 1, 0); break; }
            }
            if (LeftPortal.r < 0)
                for (int r = midRow + 1; r < Rows; r++)
                    if (IsWalkable(r, 0, false)) { LeftPortal = (r, 0); break; }

            int lr = LeftPortal.r;
            if (lr >= 0)
                for (int c = Cols - 1; c >= 0; c--)
                    if (IsWalkable(lr, c, false)) { RightPortal = (lr, c); break; }
        }

        /// <summary>Гарантирует минимальное количество бонусов на уровне.</summary>
        private void EnsureExtraPickups()
        {
            var rng = new Random();
            while (PowerPellets.Count < 6) PlacePickup('.', PowerPellets, rng, 'o');
            while (Cherries.Count < 2) PlacePickup('.', Cherries, rng, 'C');
            while (Hearts.Count < 2) PlacePickup('.', Hearts, rng, 'H');
        }

        /// <summary>Ставит бонус в случайную свободную клетку.</summary>
        private void PlacePickup(char need, List<(int r, int c)> list, Random rng, char symbol)
        {
            int tries = 0;
            while (tries < 1000)
            {
                tries++;
                int r = rng.Next(1, Rows - 1);
                int c = rng.Next(1, Cols - 1);
                if (Grid[r, c] == need)
                {
                    Grid[r, c] = symbol;
                    Pellets.Remove((r, c));
                    list.Add((r, c));
                    return;
                }
            }
        }

        /// <summary>Проверяет, можно ли пройти в клетку (с учётом стен и дверей).</summary>
        public bool IsWalkable(int r, int c, bool isGhost)
        {
            if (c < 0 || c >= Cols)
            {
                if (r < 0 || r >= Rows) return false;
                int edgeC = c < 0 ? 0 : Cols - 1;
                char edgeChar = Grid[r, edgeC];
                if (edgeChar == '#' || (edgeChar == '-' && !isGhost)) return false;
                return true;
            }
            if (r < 0 || r >= Rows) return false;
            char ch = Grid[r, c];
            if (ch == '#') return false;
            if (ch == '-' && !isGhost) return false;
            return true;
        }

        /// <summary>Количество оставшихся пеллет (обычных + усиливающих).</summary>
        public int RemainingDots => Pellets.Count + PowerPellets.Count;

        /// <summary>Удаляет пеллет/бонус с клетки и очищает её.</summary>
        public void RemovePellet(int r, int c)
        {
            Pellets.Remove((r, c));
            PowerPellets.Remove((r, c));
            Cherries.Remove((r, c));
            Hearts.Remove((r, c));
            if (Grid[r, c] == '.' || Grid[r, c] == 'o' || Grid[r, c] == 'C' || Grid[r, c] == 'H')
                Grid[r, c] = ' ';
        }
    }

    // ============================================================
    // SOUND MANAGER — синхронное открытие и надёжный запуск музыки
    // ============================================================
    public sealed class SoundManager : IDisposable
    {
        [DllImport("winmm.dll", CharSet = CharSet.Auto)]
        private static extern int mciSendString(
            string lpstrCommand,
            StringBuilder lpstrReturnString,
            int uReturnLength,
            IntPtr hwndCallback);

        [DllImport("winmm.dll", CharSet = CharSet.Auto, EntryPoint = "mciSendString")]
        private static extern int mciSendStringSimple(
            string lpstrCommand,
            string lpstrReturnString,
            int uReturnLength,
            IntPtr hwndCallback);

        private const string MusicAlias = "pm_music";
        private const string SirenAlias = "pm_siren";
        private const string GhostAlias = "pm_ghost";
        private const string WinAlias = "pm_win";
        private const string LoseAlias = "pm_lose";
        private const string DeathAlias = "pm_death";

        private const string EatAliasPrefix = "pm_eat";
        private const int EatVoices = 4;

        private readonly System.Collections.Concurrent.BlockingCollection<Action> _queue =
            new System.Collections.Concurrent.BlockingCollection<Action>();
        private readonly System.Threading.Thread _worker;

        private volatile bool _musicLoaded;
        private volatile bool _musicShouldPlay;
        private volatile bool _sirenLoaded;
        private volatile bool _sirenShouldPlay;

        private string _musicPath;

        private System.Threading.Timer _musicWatchdog;
        private System.Threading.Timer _sirenWatchdog;

        private DateTime _lastEat = DateTime.MinValue;
        private int _eatVoiceIndex = 0;
        private readonly object _eatLock = new object();

        private volatile int _currentMusicVolume = 600;

        private readonly object _musicLock = new object();

        /// <summary>Конструктор: синхронно открывает музыку и запускает фоновый поток для остальных звуков.</summary>
        public SoundManager()
        {
            _worker = new System.Threading.Thread(WorkerLoop) { IsBackground = true, Name = "MciSoundWorker" };
            _worker.Start();

            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets");
            string Resolve(string hyphenName, string spaceName)
            {
                var candidates = new[]
                {
                    Path.Combine(dir, spaceName + ".mp3"),
                    Path.Combine(dir, hyphenName + ".wav"),
                    Path.Combine(dir, hyphenName + ".mp3"),
                    Path.Combine(dir, spaceName + ".wav")
                };
                foreach (var c in candidates)
                    if (File.Exists(c)) return c;
                return null;
            }

            _musicPath = Resolve("PacMan-main-menu-song", "PacMan main menu song");

            // Открываем музыку СИНХРОННО, чтобы к моменту StartMusic() она была готова
            if (!string.IsNullOrEmpty(_musicPath))
            {
                int res = mciSendStringSimple($"open \"{_musicPath}\" type mpegvideo alias {MusicAlias}", null, 0, IntPtr.Zero);
                if (res != 0)
                    res = mciSendStringSimple($"open \"{_musicPath}\" alias {MusicAlias}", null, 0, IntPtr.Zero);
                if (res == 0)
                {
                    _musicLoaded = true;
                    mciSendStringSimple($"setaudio {MusicAlias} volume to {_currentMusicVolume}", null, 0, IntPtr.Zero);
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine($"[Sound] Не удалось открыть музыку: {_musicPath}, код {res}");
                }
            }

            // Остальные звуки открываем через очередь
            EnqueueOpen(SirenAlias, Resolve("PacMan-sirene", "PacMan sirene"), isSiren: true);
            EnqueueOpen(GhostAlias, Resolve("PacMan-eat-ghost", "PacMan eat ghost"));
            EnqueueOpen(WinAlias, Resolve("PacMan-score-or-end-game", "PacMan score or end game"));
            EnqueueOpen(LoseAlias, Resolve("PacMan-game-over", "PacMan game over"));
            EnqueueOpen(DeathAlias, Resolve("PacMan-death", "PacMan death"));

            var eatPath = Resolve("PacMan-eat-fruits", "PacMan eat fruits");
            if (eatPath != null)
                for (int i = 0; i < EatVoices; i++)
                    EnqueueOpen($"{EatAliasPrefix}{i}", eatPath);

            StartMusicWatchdog();
        }

        /// <summary>Добавляет в очередь открытие звукового файла с заданным алиасом.</summary>
        private void EnqueueOpen(string alias, string path, bool isMusic = false, bool isSiren = false)
        {
            if (path == null)
            {
                System.Diagnostics.Debug.WriteLine($"[Sound] Файл для {alias} НЕ НАЙДЕН");
                return;
            }
            _queue.Add(() =>
            {
                int res = mciSendStringSimple($"open \"{path}\" type mpegvideo alias {alias}", null, 0, IntPtr.Zero);
                if (res != 0)
                    res = mciSendStringSimple($"open \"{path}\" alias {alias}", null, 0, IntPtr.Zero);
                System.Diagnostics.Debug.WriteLine($"[Sound] open {alias} = {res} ({path})");
                if (res == 0)
                {
                    if (isMusic)
                    {
                        _musicLoaded = true;
                        mciSendStringSimple($"setaudio {MusicAlias} volume to {_currentMusicVolume}", null, 0, IntPtr.Zero);
                    }
                    if (isSiren) _sirenLoaded = true;
                }
            });
        }

        /// <summary>Фоновый цикл обработки очереди MCI-команд.</summary>
        private void WorkerLoop()
        {
            try
            {
                foreach (var action in _queue.GetConsumingEnumerable())
                {
                    try { action(); } catch { }
                }
            }
            catch { }
        }

        /// <summary>Проигрывает звук один раз (stop → seek → play).</summary>
        private void PlayOnce(string alias)
        {
            _queue.Add(() =>
            {
                mciSendStringSimple($"stop {alias}", null, 0, IntPtr.Zero);
                mciSendStringSimple($"seek {alias} to start", null, 0, IntPtr.Zero);
                mciSendStringSimple($"play {alias}", null, 0, IntPtr.Zero);
            });
        }

        /// <summary>Запрашивает статус MCI-устройства (mode, position и т.п.).</summary>
        private string QueryStatus(string alias, string what)
        {
            try
            {
                var sb = new StringBuilder(64);
                int res = mciSendString($"status {alias} {what}", sb, sb.Capacity, IntPtr.Zero);
                if (res != 0) return "";
                return sb.ToString().Trim();
            }
            catch { return ""; }
        }

        // ---- УПРАВЛЕНИЕ МУЗЫКОЙ ----
        /// <summary>Запускает музыку с зацикливанием (параметр repeat). Не открывает файл заново.</summary>
        private void PlayMusicSync()
        {
            lock (_musicLock)
            {
                if (!_musicLoaded) return;

                string mode = QueryStatus(MusicAlias, "mode").ToLowerInvariant();
                if (mode == "playing") return; // уже играет — не трогаем

                mciSendStringSimple($"setaudio {MusicAlias} volume to {_currentMusicVolume}", null, 0, IntPtr.Zero);
                mciSendStringSimple($"seek {MusicAlias} to start", null, 0, IntPtr.Zero);
                // repeat — ключевой параметр для зацикливания
                mciSendStringSimple($"play {MusicAlias} repeat", null, 0, IntPtr.Zero);
            }
        }

        /// <summary>Сторож музыки: каждые 1.5 сек проверяет, играет ли трек, и перезапускает при необходимости.</summary>
        private void StartMusicWatchdog()
        {
            if (_musicWatchdog != null) return;
            _musicWatchdog = new System.Threading.Timer(_ =>
            {
                if (!_musicShouldPlay || !_musicLoaded) return;
                try
                {
                    string mode = QueryStatus(MusicAlias, "mode").ToLowerInvariant();
                    if (mode != "playing")
                    {
                        PlayMusicSync();
                    }
                }
                catch { }
            }, null, 1500, 1500);
        }
        /// <summary>Запускает музыку. Если файл ещё не открыт — открывает и запускает.</summary>
        public void StartMusic()
        {
            _musicShouldPlay = true;
            PlayMusicSync();
        }

        /// <summary>Останавливает музыку.</summary>
        public void StopMusic()
        {
            _musicShouldPlay = false;
            lock (_musicLock)
            {
                mciSendStringSimple($"stop {MusicAlias}", null, 0, IntPtr.Zero);
            }
        }

        /// <summary>Включает сирену погони.</summary>
        public void StartSiren()
        {
            if (_sirenShouldPlay) return;
            _sirenShouldPlay = true;
            _queue.Add(() =>
            {
                if (!_sirenLoaded) return;
                mciSendStringSimple($"stop {SirenAlias}", null, 0, IntPtr.Zero);
                mciSendStringSimple($"seek {SirenAlias} to start", null, 0, IntPtr.Zero);
                mciSendStringSimple($"play {SirenAlias}", null, 0, IntPtr.Zero);
            });
        }

        /// <summary>Выключает сирену.</summary>
        public void StopSiren()
        {
            if (!_sirenShouldPlay) return;
            _sirenShouldPlay = false;
            _queue.Add(() => mciSendStringSimple($"stop {SirenAlias}", null, 0, IntPtr.Zero));
        }

        /// <summary>Меняет громкость музыки (0..1). Применяется мгновенно через setaudio.</summary>
        public void SetMusicVolume(double v)
        {
            int newVol = (int)Math.Round(Math.Max(0, Math.Min(1, v)) * 1000.0);
            if (newVol == _currentMusicVolume) return;

            _currentMusicVolume = newVol;

            if (_musicLoaded)
            {
                lock (_musicLock)
                {
                    mciSendStringSimple($"setaudio {MusicAlias} volume to {_currentMusicVolume}", null, 0, IntPtr.Zero);
                }
            }
        }

        /// <summary>Звук поедания пеллета (не чаще раза в 15 мс).</summary>
        public void Eat()
        {
            var now = DateTime.Now;
            if ((now - _lastEat).TotalMilliseconds < 15) return;
            _lastEat = now;

            int voice;
            lock (_eatLock)
            {
                voice = _eatVoiceIndex;
                _eatVoiceIndex = (_eatVoiceIndex + 1) % EatVoices;
            }
            string alias = $"{EatAliasPrefix}{voice}";

            _queue.Add(() =>
            {
                mciSendStringSimple($"stop {alias}", null, 0, IntPtr.Zero);
                mciSendStringSimple($"seek {alias} to start", null, 0, IntPtr.Zero);
                mciSendStringSimple($"play {alias}", null, 0, IntPtr.Zero);
            });
        }

        public void EatGhost() => PlayOnce(GhostAlias);
        public void Win() => PlayOnce(WinAlias);
        public void Lose() => PlayOnce(LoseAlias);
        public void Death() => PlayOnce(DeathAlias);

        /// <summary>Освобождает все MCI-ресурсы и останавливает потоки.</summary>
        public void Dispose()
        {
            _musicShouldPlay = false;
            _sirenShouldPlay = false;

            try { _musicWatchdog?.Dispose(); } catch { }
            try { _sirenWatchdog?.Dispose(); } catch { }
            _musicWatchdog = null;
            _sirenWatchdog = null;

            var aliases = new List<string>
            {
                MusicAlias, SirenAlias, GhostAlias, WinAlias, LoseAlias, DeathAlias
            };
            for (int i = 0; i < EatVoices; i++)
                aliases.Add($"{EatAliasPrefix}{i}");

            foreach (var a in aliases)
            {
                string alias = a;
                _queue.Add(() =>
                {
                    try
                    {
                        mciSendStringSimple($"stop {alias}", null, 0, IntPtr.Zero);
                        mciSendStringSimple($"close {alias}", null, 0, IntPtr.Zero);
                    }
                    catch { }
                });
            }
            _queue.CompleteAdding();
        }
    }

    /// <summary>Кастомный слайдер с градиентной полосой и жёлтым бегунком.</summary>
    public class StylishTrackBar : TrackBar
    {
        public Color TrackColor { get; set; } = Color.FromArgb(40, 40, 60);
        public Color FillColor { get; set; } = Color.FromArgb(60, 60, 200);
        public Color ThumbColor { get; set; } = Color.FromArgb(255, 220, 0);

        private bool _dragging;
        private int _value;

        public new int Value
        {
            get => _value;
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (_value != v)
                {
                    _value = v;
                    Invalidate();
                    OnValueChanged(EventArgs.Empty);
                }
            }
        }

        public StylishTrackBar()
        {
            SetStyle(ControlStyles.UserPaint
                   | ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
            TickStyle = TickStyle.None;
            Height = 40;
        }

        private int Pad => 14;
        private int TrackY => Height / 2;
        private int TrackH => 6;
        private int TrackX => Pad;
        private int TrackW => Width - Pad * 2;

        /// <summary>Переводит координату X мыши в значение слайдера.</summary>
        private int ValueFromX(int x)
        {
            double ratio = (double)(x - TrackX) / Math.Max(1, TrackW);
            ratio = Math.Max(0, Math.Min(1, ratio));
            return Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                Value = ValueFromX(e.X);
                Capture = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) Value = ValueFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (_dragging) { _dragging = false; Capture = false; Invalidate(); }
            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Down) Value--;
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Up) Value++;
            base.OnKeyDown(e);
        }

        /// <summary>Отрисовка слайдера: трек, заполнение, бегунок и деления.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(this.Parent?.BackColor ?? Color.Black);

            int trackY = TrackY, trackH = TrackH, trackX = TrackX, trackW = TrackW;

            using (var trackBrush = new SolidBrush(TrackColor))
            using (var trackPath = RoundedRect(trackX, trackY - trackH / 2, trackW, trackH, trackH / 2))
                g.FillPath(trackBrush, trackPath);

            double ratio = (double)(Value - Minimum) / Math.Max(1, Maximum - Minimum);
            ratio = Math.Max(0, Math.Min(1, ratio));
            int fillW = (int)(trackW * ratio);

            if (fillW > 0)
            {
                using var fillBrush = new SolidBrush(FillColor);
                using var fillPath = RoundedRect(trackX, trackY - trackH / 2, Math.Max(trackH, fillW), trackH, trackH / 2);
                g.FillPath(fillBrush, fillPath);
            }

            int thumb = 12;
            int thumbX = trackX + fillW - thumb / 2;
            using (var b = new SolidBrush(ThumbColor))
            using (var p = new Pen(Color.Black, 1.5f))
            {
                g.FillEllipse(b, thumbX, trackY - thumb / 2, thumb, thumb);
                g.DrawEllipse(p, thumbX, trackY - thumb / 2, thumb, thumb);
            }

            const int intervals = 5;
            using var tickPen = new Pen(Color.FromArgb(80, 80, 100), 1);
            for (int i = 0; i <= intervals; i++)
            {
                int tx = trackX + (int)(trackW * (double)i / intervals);
                g.DrawLine(tickPen, tx, trackY + trackH / 2 + 3, tx, trackY + trackH / 2 + 8);
            }
        }

        /// <summary>Строит скруглённый прямоугольник для отрисовки полосы.</summary>
        private static GraphicsPath RoundedRect(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>Игрок Пакман: позиция, направление, отрисовка.</summary>
    public sealed class PacMan
    {
        public double X { get; set; }
        public double Y { get; set; }
        public Direction CurrentDir { get; set; } = Direction.None;
        public Direction DesiredDir { get; set; } = Direction.None;
        public Direction Facing { get; set; } = Direction.Left;
        private double _phase;

        /// <summary>Сбрасывает позицию и направление игрока.</summary>
        public void Reset(double x, double y)
        {
            X = x; Y = y;
            CurrentDir = Direction.None;
            DesiredDir = Direction.None;
            Facing = Direction.Left;
            _phase = 0;
        }

        /// <summary>Пытается повернуть в желаемом направлении, если клетка впереди свободна.</summary>
        public void TryTurn(Maze maze)
        {
            if (DesiredDir == Direction.None) return;
            int r = (int)Math.Round(Y);
            int c = (int)Math.Round(X);
            var (dr, dc) = DirVec(DesiredDir);
            if (!maze.IsWalkable(r + dr, c + dc, false)) return;
            if (Math.Abs(X - c) < 0.25 && Math.Abs(Y - r) < 0.25)
            {
                X = c; Y = r;
                CurrentDir = DesiredDir;
                Facing = DesiredDir;
                DesiredDir = Direction.None;
            }
        }

        /// <summary>Передвигает Пакмана за dt с заданной скоростью, учитывая стены и порталы.</summary>
        public void Move(Maze maze, double speed, double dt)
        {
            if (CurrentDir == Direction.None && DesiredDir == Direction.None) return;
            double dist = speed * dt;
            if (dist <= 0) return;

            if (CurrentDir == Direction.None)
            {
                var (ddr, ddc) = DirVec(DesiredDir);
                int rr = (int)Math.Round(Y);
                int cc = (int)Math.Round(X);
                if (maze.IsWalkable(rr + ddr, cc + ddc, false))
                {
                    CurrentDir = DesiredDir;
                    Facing = DesiredDir;
                    DesiredDir = Direction.None;
                }
                else return;
            }

            TryTurn(maze);

            var (dr, dc) = DirVec(CurrentDir);
            int r = (int)Math.Round(Y);
            int c = (int)Math.Round(X);

            if (!maze.IsWalkable(r + dr, c + dc, false)) { X = c; Y = r; return; }

            X += dc * dist;
            Y += dr * dist;

            if (dr != 0) X = c;
            if (dc != 0) Y = r;

            if (X < -0.5) X += maze.Cols;
            if (X > maze.Cols - 0.5) X -= maze.Cols;

            if (maze.LeftPortal.r >= 0 && Math.Abs(Y - maze.LeftPortal.r) < 0.5 && X < -0.5)
            {
                X = maze.RightPortal.c - 1; Y = maze.RightPortal.r; return;
            }
            if (maze.RightPortal.r >= 0 && Math.Abs(Y - maze.RightPortal.r) < 0.5 && X > maze.Cols - 0.5)
            {
                X = maze.LeftPortal.c + 1; Y = maze.LeftPortal.r; return;
            }
        }

        /// <summary>Рисует Пакмана в виде жёлтого круга с ртом, открытым в сторону движения.</summary>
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

        /// <summary>Вектор смещения (dr, dc) для заданного направления.</summary>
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
    }

    /// <summary>Типы призраков: преследователь, засадник, бродяга.</summary>
    public enum GhostType { Chaser, Ambusher, Wanderer }

    /// <summary>Искусственный интеллект призраков: выбор направления на перекрёстках.</summary>
    public static class GhostAI
    {
        private static readonly Random _rng = new();

        /// <summary>Выбирает направление для призрака в зависимости от его типа и позиции Пакмана.</summary>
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

        /// <summary>Возвращает направление, ведущее к клетке (tr, tc) по манхэттенскому расстоянию.</summary>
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

        /// <summary>Противоположное направление.</summary>
        public static Direction Opp(Direction d) => d switch
        {
            Direction.Up => Direction.Down,
            Direction.Down => Direction.Up,
            Direction.Left => Direction.Right,
            Direction.Right => Direction.Left,
            _ => Direction.None
        };
    }

    /// <summary>Призрак: позиция, состояние испуга/съеденности, отрисовка.</summary>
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

        /// <summary>Сбрасывает призрака в начальную позицию.</summary>
        public void Reset(double x, double y)
        {
            X = x; Y = y;
            Dir = Direction.Left;
            Frightened = false;
            Eaten = false;
            FrightenedTimeLeft = 0;
        }

        /// <summary>Передвигает призрака за dt; если съеден — возвращает на базу по BFS-пути.</summary>
        public void Move(Maze maze, double speed, double dt, (int r, int c) pacCell)
        {
            if (Eaten)
            {
                var gs = maze.GhostStart;
                double eatStep = speed * 2.5 * dt;

                int rr = (int)Math.Round(Y);
                int cc = (int)Math.Round(X);
                bool atCenter = Math.Abs(X - cc) < 0.05 && Math.Abs(Y - rr) < 0.05;

                if (atCenter)
                {
                    X = cc; Y = rr;

                    if (rr == gs.r && cc == gs.c)
                    {
                        Eaten = false;
                        Frightened = false;
                        FrightenedTimeLeft = 0;
                        Dir = Direction.Right;
                        return;
                    }

                    var nd = FindPathDirection(maze, rr, cc, gs.r, gs.c, Dir);
                    if (nd != Direction.None) Dir = nd;
                }

                var (dr, dc) = PacMan.DirVec(Dir);
                int tr = rr + dr, tc = cc + dc;

                if (!maze.IsWalkable(tr, tc, true)) { X = cc; Y = rr; return; }

                double targetX = tc, targetY = tr;
                double dx = targetX - X, dy = targetY - Y;
                double dist = Math.Sqrt(dx * dx + dy * dy);

                if (dist <= eatStep || dist < 0.0001) { X = targetX; Y = targetY; }
                else { X += dx / dist * eatStep; Y += dy / dist * eatStep; }
                return;
            }

            bool atCenter2 = Math.Abs(X - Math.Round(X)) < 0.05 && Math.Abs(Y - Math.Round(Y)) < 0.05;
            if (atCenter2)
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
                    else
                    {
                        var back = GhostAI.Opp(Dir);
                        var (dr, dc) = PacMan.DirVec(back);
                        if (maze.IsWalkable(r + dr, c + dc, true)) Dir = back;
                    }
                }
                else
                {
                    var d = GhostAI.Choose(Type, maze, r, c, Dir, pacCell);
                    if (d != Direction.None) Dir = d;
                }
            }

            double dist2 = speed * dt;
            var (drr, dcc) = PacMan.DirVec(Dir);
            int rr2 = (int)Math.Round(Y), cc2 = (int)Math.Round(X);
            if (maze.IsWalkable(rr2 + drr, cc2 + dcc, true))
            {
                X += dcc * dist2;
                Y += drr * dist2;
                if (X < -0.5) X += maze.Cols;
                if (X > maze.Cols - 0.5) X -= maze.Cols;
            }
            else
            {
                X = Math.Round(X);
                Y = Math.Round(Y);
            }

            if (maze.LeftPortal.r >= 0 && Math.Abs(Y - maze.LeftPortal.r) < 0.5 && X < -0.5)
            {
                X = maze.RightPortal.c - 1; Y = maze.RightPortal.r; return;
            }
            if (maze.RightPortal.r >= 0 && Math.Abs(Y - maze.RightPortal.r) < 0.5 && X > maze.Cols - 0.5)
            {
                X = maze.LeftPortal.c + 1; Y = maze.LeftPortal.r; return;
            }
        }

        /// <summary>BFS-поиск первого шага на пути к цели (для съеденного призрака).</summary>
        private static Direction FindPathDirection(Maze maze, int sr, int sc, int tr, int tc, Direction fallback)
        {
            if (sr == tr && sc == tc) return Direction.None;

            int rows = maze.Rows, cols = maze.Cols;
            var visited = new bool[rows, cols];
            var firstDir = new Direction[rows, cols];
            var queue = new Queue<(int r, int c)>();

            queue.Enqueue((sr, sc));
            visited[sr, sc] = true;

            var order = new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right };

            while (queue.Count > 0)
            {
                var (r, c) = queue.Dequeue();
                foreach (var d in order)
                {
                    var (dr, dc) = PacMan.DirVec(d);
                    int nr = r + dr, nc = c + dc;
                    if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;
                    if (visited[nr, nc]) continue;
                    if (!maze.IsWalkable(nr, nc, true)) continue;

                    visited[nr, nc] = true;
                    firstDir[nr, nc] = (r == sr && c == sc) ? d : firstDir[r, c];

                    if (nr == tr && nc == tc) return firstDir[nr, nc];
                    queue.Enqueue((nr, nc));
                }
            }
            return fallback;
        }

        /// <summary>Рисует призрака (обычного, испуганного или только глаза).</summary>
        public void Draw(Graphics g, float cell)
        {
            float cx = (float)(X * cell + cell / 2);
            float cy = (float)(Y * cell + cell / 2);
            float r = cell * 0.36f;

            float eyeW = r * 0.5f, eyeH = r * 0.6f;
            float dx = 0, dy = 0;
            switch (Dir)
            {
                case Direction.Left: dx = -r * 0.2f; break;
                case Direction.Right: dx = r * 0.2f; break;
                case Direction.Up: dy = -r * 0.2f; break;
                case Direction.Down: dy = r * 0.2f; break;
            }

            if (!Eaten)
            {
                Color c;
                if (Frightened)
                {
                    if (FrightenedTimeLeft < 2.0 && ((int)(FrightenedTimeLeft * 6) % 2 == 0))
                        c = Color.White;
                    else
                        c = Color.FromArgb(255, 33, 33, 222);
                }
                else
                {
                    c = Color.FromArgb(255, NormalColor.R, NormalColor.G, NormalColor.B);
                }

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

                using var white = new SolidBrush(Color.FromArgb(255, 255, 255, 255));
                using var black = new SolidBrush(Color.FromArgb(255, 0, 0, 0));
                g.FillEllipse(white, cx - r * 0.6f, cy - r * 0.5f, eyeW, eyeH);
                g.FillEllipse(white, cx + r * 0.1f, cy - r * 0.5f, eyeW, eyeH);

                g.FillEllipse(black, cx - r * 0.4f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
                g.FillEllipse(black, cx + r * 0.3f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
            }
            else
            {
                using var whiteA = new SolidBrush(Color.FromArgb(170, 255, 255, 255));
                using var blackA = new SolidBrush(Color.FromArgb(170, 0, 0, 0));

                g.FillEllipse(whiteA, cx - r * 0.6f, cy - r * 0.5f, eyeW, eyeH);
                g.FillEllipse(whiteA, cx + r * 0.1f, cy - r * 0.5f, eyeW, eyeH);

                g.FillEllipse(blackA, cx - r * 0.4f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
                g.FillEllipse(blackA, cx + r * 0.3f + dx, cy - r * 0.3f + dy, eyeW * 0.5f, eyeH * 0.5f);
            }
        }
    }

    /// <summary>Игровой движок: логика уровня, обновление, отрисовка, звук.</summary>
    public sealed class GameEngine : IDisposable
    {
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
        private Bitmap _mazeBitmap;
        private int _levelIndex, _score, _lives = 3;
        private PacMan _pac;
        private readonly List<Ghost> _ghosts = new();

        private double _powerPulse;
        private double _lastTick;
        private bool _isRunning;
        private double _speedBoostTimeLeft = 0;

        public event Action<int> ScoreChanged;
        public event Action<int> LivesChanged;
        public event Action<int> LevelChanged;
        public event Action<int> GameOver;
        public event Action<int> GameWon;
        public event Action GameStarted;
        public event Action RepaintRequested;

        public bool IsRunning => _isRunning;

        /// <summary>Устанавливает желаемое направление Пакмана (с мгновенным поворотом, если возможно).</summary>
        public void SetDirection(Direction d)
        {
            if (_pac == null || _maze == null) return;
            _pac.DesiredDir = d;
            int r = (int)Math.Round(_pac.Y);
            int c = (int)Math.Round(_pac.X);
            var (dr, dc) = PacMan.DirVec(d);
            if (_maze.IsWalkable(r + dr, c + dc, false) &&
                Math.Abs(_pac.X - c) < 0.25 && Math.Abs(_pac.Y - r) < 0.25)
            {
                _pac.X = c; _pac.Y = r;
                _pac.CurrentDir = d;
                _pac.Facing = d;
            }
        }

        /// <summary>Останавливает Пакмана (при отпускании клавиш).</summary>
        public void StopPac()
        {
            if (_pac == null) return;
            _pac.X = Math.Round(_pac.X);
            _pac.Y = Math.Round(_pac.Y);
            _pac.CurrentDir = Direction.None;
            _pac.DesiredDir = Direction.None;
        }

        /// <summary>Начинает новую игру: сбрасывает счёт, жизни и загружает первый уровень.</summary>
        public void Start()
        {
            _score = 0; _lives = 3; _levelIndex = 0;
            _speedBoostTimeLeft = 0;
            ScoreChanged?.Invoke(_score);
            LivesChanged?.Invoke(_lives);
            LevelChanged?.Invoke(_levelIndex + 1);
            LoadLevel(_levelIndex);
            _isRunning = true;
            _lastTick = Environment.TickCount / 1000.0;
            GameStarted?.Invoke();
        }

        /// <summary>Ставит игру на паузу и выключает сирену.</summary>
        public void Pause()
        {
            IsPaused = true;
            Sound.StopSiren();
        }

        /// <summary>Снимает паузу.</summary>
        public void Resume()
        {
            IsPaused = false;
            _lastTick = Environment.TickCount / 1000.0;
        }

        /// <summary>Останавливает игру (возврат в меню).</summary>
        public void StopGame()
        {
            _isRunning = false;
            IsPaused = false;
            Sound.StopSiren();
        }

        /// <summary>Строит кэшированное изображение лабиринта (стены, двери).</summary>
        private void BuildMazeBitmap()
        {
            _mazeBitmap?.Dispose();
            int w = _maze.Cols * (int)Cell;
            int h = _maze.Rows * (int)Cell;
            _mazeBitmap = new Bitmap(w, h);

            using var g = Graphics.FromImage(_mazeBitmap);
            g.Clear(Color.Black);
            g.SmoothingMode = SmoothingMode.None;

            using var wallFill = new SolidBrush(Color.FromArgb(25, 25, 166));
            using var wallStroke = new Pen(Color.FromArgb(33, 33, 222), 2);
            using var door = new SolidBrush(Color.FromArgb(255, 184, 255));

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
                        g.FillRectangle(door, c * Cell, r * Cell + Cell / 2 - 1.5f, Cell, 3);
                    }
                }
        }

        /// <summary>Загружает уровень по индексу, создаёт Пакмана и призраков.</summary>
        private void LoadLevel(int idx)
        {
            _ghosts.Clear();
            _powerPulse = 0;
            _speedBoostTimeLeft = 0;

            string[] rows;
            if (EndlessMode) rows = MazeGenerator.Generate(43, 39);
            else if (idx < Levels.All.Length) rows = Levels.All[idx];
            else rows = MazeGenerator.Generate(21, 19);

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
            BuildMazeBitmap();
        }

        /// <summary>Основной тик игры: движение, сбор пеллет, столкновения, смена уровня.</summary>
        public void Tick()
        {
            if (!_isRunning || IsPaused) return;
            if (_maze == null || _pac == null) return;

            double now = Environment.TickCount / 1000.0;
            double dt = _lastTick == 0 ? 0.016 : Math.Min(0.05, now - _lastTick);
            _lastTick = now;

            if (_speedBoostTimeLeft > 0) _speedBoostTimeLeft -= dt;

            double pacSpeed = _settings.PacSpeed;
            if (_speedBoostTimeLeft > 0) pacSpeed *= 1.5;

            _pac.TryTurn(_maze);
            _pac.Move(_maze, pacSpeed, dt);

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
                    Sound.Eat();
                    foreach (var g in _ghosts)
                        if (!g.Eaten)
                        {
                            g.Frightened = true;
                            g.FrightenedTimeLeft = 7.0;
                        }
                }
                else if (ch == 'C')
                {
                    _maze.RemovePellet(pr, pc);
                    _score += 100;
                    ScoreChanged?.Invoke(_score);
                    _speedBoostTimeLeft = 5.0;
                    Sound.Eat();
                }
                else if (ch == 'H')
                {
                    _maze.RemovePellet(pr, pc);
                    _score += 100;
                    _lives++;
                    LivesChanged?.Invoke(_lives);
                    ScoreChanged?.Invoke(_score);
                    Sound.Eat();
                }
            }

            var pacCell = ((int)Math.Round(_pac.Y), (int)Math.Round(_pac.X));
            bool levelCompleted = false;

            foreach (var g in _ghosts)
            {
                if (g.Frightened && !g.Eaten)
                {
                    g.FrightenedTimeLeft -= dt;
                    if (g.FrightenedTimeLeft <= 0)
                    {
                        g.Frightened = false;
                        g.FrightenedTimeLeft = 0;
                    }
                }
                g.Move(_maze, _settings.GhostSpeed, dt, pacCell);

                if (Math.Abs(g.X - _pac.X) < 0.6 && Math.Abs(g.Y - _pac.Y) < 0.6)
                {
                    if (!g.Eaten)
                    {
                        if (g.Frightened)
                        {
                            g.Eaten = true;
                            g.Frightened = false;
                            g.FrightenedTimeLeft = 0;
                            g.X = Math.Round(g.X);
                            g.Y = Math.Round(g.Y);
                            _score += 200;
                            ScoreChanged?.Invoke(_score);
                            Sound.EatGhost();
                        }
                        else
                        {
                            _lives--;
                            LivesChanged?.Invoke(_lives);

                            if (_lives <= 0)
                            {
                                Sound.Lose();
                                EndGame();
                                return;
                            }
                            else Sound.Death();

                            _pac.Reset(_maze.PacStart.c, _maze.PacStart.r);

                            for (int i = 0; i < _ghosts.Count; i++)
                            {
                                var start = _maze.GhostStarts[i % _maze.GhostStarts.Count];
                                _ghosts[i].Reset(start.c, start.r);
                            }

                            Sound.StopSiren();
                            return;
                        }
                    }
                }

                if (_maze.RemainingDots == 0)
                {
                    levelCompleted = true;
                    break;
                }
            }

            if (levelCompleted)
            {
                _levelIndex++;
                LevelChanged?.Invoke(_levelIndex + 1);
                LoadLevel(_levelIndex);

                if (!EndlessMode && _levelIndex >= Levels.All.Length)
                {
                    _isRunning = false;
                    Sound.StopSiren();
                    Sound.Win();
                    GameWon?.Invoke(_score);
                    return;
                }
            }

            bool anyNear = false;
            foreach (var h in _ghosts)
            {
                if (!h.Eaten && !h.Frightened &&
                    Math.Abs(h.X - _pac.X) + Math.Abs(h.Y - _pac.Y) < 6)
                {
                    anyNear = true;
                    break;
                }
            }

            if (anyNear) Sound.StartSiren();
            else Sound.StopSiren();

            RepaintRequested?.Invoke();
        }

        /// <summary>Завершает игру и вызывает событие GameOver.</summary>
        private void EndGame()
        {
            _isRunning = false;
            Sound.StopSiren();
            GameOver?.Invoke(_score);
        }

        /// <summary>Полная отрисовка игрового мира: лабиринт, пеллеты, бонусы, призраки, Пакман, порталы.</summary>
        public void Draw(Graphics g)
        {
            if (_maze == null) return;
            if (_mazeBitmap == null) BuildMazeBitmap();

            g.DrawImage(_mazeBitmap, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using var dotBrush = new SolidBrush(Color.FromArgb(255, 229, 180));
            _powerPulse += 0.15;
            float powerSize = 10 + (float)Math.Sin(_powerPulse) * 2f;

            foreach (var (r, c) in _maze.Pellets)
                g.FillEllipse(dotBrush, c * Cell + Cell / 2 - 2, r * Cell + Cell / 2 - 2, 4, 4);

            foreach (var (r, c) in _maze.PowerPellets)
                g.FillEllipse(dotBrush, c * Cell + Cell / 2 - powerSize / 2, r * Cell + Cell / 2 - powerSize / 2, powerSize, powerSize);

            using (var cherryBrush = new SolidBrush(Color.FromArgb(220, 20, 60)))
            using (var stemPen = new Pen(Color.FromArgb(60, 160, 60), 2))
            {
                foreach (var (r, c) in _maze.Cherries)
                {
                    float cx = c * Cell + Cell / 2f;
                    float cy = r * Cell + Cell / 2f;
                    float rad = Cell * 0.18f;
                    g.FillEllipse(cherryBrush, cx - rad * 2.1f, cy, rad * 1.8f, rad * 1.8f);
                    g.FillEllipse(cherryBrush, cx + rad * 0.3f, cy, rad * 1.8f, rad * 1.8f);
                    g.DrawLine(stemPen, cx - rad * 1.2f, cy, cx, cy - rad * 1.8f);
                    g.DrawLine(stemPen, cx + rad * 1.2f, cy, cx, cy - rad * 1.8f);
                }
            }

            using (var heartBrush = new SolidBrush(Color.FromArgb(255, 60, 90)))
            {
                foreach (var (r, c) in _maze.Hearts)
                {
                    float cx = c * Cell + Cell / 2f;
                    float cy = r * Cell + Cell / 2f;
                    float rad = Cell * 0.17f;

                    g.FillEllipse(heartBrush, cx - rad * 1.6f, cy - rad * 0.9f, rad * 1.6f, rad * 1.6f);
                    g.FillEllipse(heartBrush, cx + rad * 0.0f, cy - rad * 0.9f, rad * 1.6f, rad * 1.6f);

                    g.FillPolygon(heartBrush, new PointF[]
                    {
                        new PointF(cx - rad * 1.6f, cy + rad * 0.05f),
                        new PointF(cx + rad * 1.6f, cy + rad * 0.05f),
                        new PointF(cx,             cy + rad * 1.9f)
                    });
                }
            }

            foreach (var gh in _ghosts) gh.Draw(g, Cell);
            _pac.Draw(g, Cell);
            DrawPortals(g);
        }

        private double _portalPulse = 0;

        /// <summary>Рисует оба портала (левый и правый), если они есть.</summary>
        private void DrawPortals(Graphics g)
        {
            if (_maze == null) return;
            if (_maze.LeftPortal.r < 0 || _maze.RightPortal.r < 0) return;

            _portalPulse += 0.15;
            DrawPortal(g, _maze.LeftPortal);
            DrawPortal(g, _maze.RightPortal);
        }

        /// <summary>Реалистичный портал: свечение, тёмный провал, вращающиеся дуги, ядро и пыль.</summary>
        private void DrawPortal(Graphics g, (int r, int c) portal)
        {
            float cx = portal.c * Cell + Cell / 2f;
            float cy = portal.r * Cell + Cell / 2f;
            float maxR = Cell * 0.65f;

            float pulse = (float)(0.85 + Math.Sin(_portalPulse) * 0.15);
            float R = maxR * pulse;

            // Внешнее свечение
            using (var glowPath = new GraphicsPath())
            {
                glowPath.AddEllipse(cx - maxR * 1.4f, cy - maxR * 1.4f, maxR * 2.8f, maxR * 2.8f);
                using (var pg = new PathGradientBrush(glowPath))
                {
                    pg.CenterColor = Color.FromArgb(100, 80, 160, 255);
                    pg.SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) };
                    g.FillPath(pg, glowPath);
                }
            }

            // Тёмный "провал" портала
            using (var holePath = new GraphicsPath())
            {
                holePath.AddEllipse(cx - R, cy - R, R * 2, R * 2);
                using (var pg = new PathGradientBrush(holePath))
                {
                    pg.CenterColor = Color.FromArgb(255, 5, 5, 30);
                    pg.SurroundColors = new[] { Color.FromArgb(255, 40, 90, 220) };
                    g.FillPath(pg, holePath);
                }
            }

            // Вращающиеся спиральные дуги
            int rings = 5;
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)(rings - 1);
                float ringR = R * (0.25f + 0.75f * t);
                float startAngle = (float)(_portalPulse * 40f * (i % 2 == 0 ? 1 : -1) + i * 45f);

                using (var pen = new Pen(Color.FromArgb((int)(220 * (1 - t * 0.6)), 120, 200, 255), 2.2f - t * 1.2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, cx - ringR, cy - ringR, ringR * 2, ringR * 2, startAngle, 120 + i * 20);
                }
            }

            // Яркое ядро
            using (var corePath = new GraphicsPath())
            {
                corePath.AddEllipse(cx - R * 0.35f, cy - R * 0.35f, R * 0.7f, R * 0.7f);
                using (var pg = new PathGradientBrush(corePath))
                {
                    pg.CenterColor = Color.FromArgb(255, 255, 255, 255);
                    pg.SurroundColors = new[] { Color.FromArgb(180, 120, 200, 255) };
                    g.FillPath(pg, corePath);
                }
            }

            // "Пыль" вокруг портала
            for (int i = 0; i < 6; i++)
            {
                double ang = _portalPulse * 0.8 + i * Math.PI / 3;
                float dist = R * (0.8f + 0.25f * (float)Math.Sin(_portalPulse * 2 + i));
                float px = cx + (float)Math.Cos(ang) * dist;
                float py = cy + (float)Math.Sin(ang) * dist;
                using var dust = new SolidBrush(Color.FromArgb(150, 180, 230, 255));
                g.FillEllipse(dust, px - 1.5f, py - 1.5f, 3, 3);
            }
        }

        /// <summary>Освобождает bitmap лабиринта и звуковые ресурсы.</summary>
        public void Dispose()
        {
            _mazeBitmap?.Dispose();
            Sound.Dispose();
        }
    }

    /// <summary>Главная форма приложения: UI, меню, пауза, обработка клавиш, таймер игры.</summary>
    public class GameForm : Form
    {
        private readonly HashSet<Keys> _heldKeys = new HashSet<Keys>();
        private Direction _lastHeldDir = Direction.None;

        private Panel _hud;
        private Panel _pauseOverlay;
        private Button _pauseResumeBtn, _pauseMenuBtn, _pauseExitBtn;
        private Panel _canvas;
        private Label _scoreValue, _livesValue, _levelValue;
        private Panel _overlay;
        private Label _overlayTitle, _overlayHint;
        private Panel _recordsPanel;
        private Label _recordsLabel;
        private Button _clearRecordsBtn;
        private StylishTrackBar _pacSpeed, _ghostSpeed, _volume;
        private Button _startBtn, _restartBtn;
        private System.Windows.Forms.Timer _timer;
        private GameEngine _engine;

        // В игре звук в 2 раза тише
        private const double GameVolumeFactor = 0.5;

        /// <summary>Панель с двойной буферизацией для плавной отрисовки.</summary>
        public class BufferedPanel : Panel
        {
            public BufferedPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
            }
        }

        /// <summary>Конструктор формы: строит UI, создаёт движок, подключает события и запускает музыку.</summary>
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
                if (File.Exists(icoPath)) Icon = new Icon(icoPath);
            }
            catch { }

            BuildUi();

            _engine = new GameEngine();
            _engine.ScoreChanged += v => _scoreValue.Text = v.ToString();
            _engine.LivesChanged += v => _livesValue.Text = v.ToString();
            _engine.LevelChanged += v =>
            {
                if (_engine.EndlessMode) _levelValue.Text = "∞";
                else _levelValue.Text = v.ToString();
            };
            _engine.GameOver += OnGameOver;
            _engine.GameWon += OnGameWon;
            _engine.GameStarted += () => _overlay.Visible = false;
            _engine.RepaintRequested += () => _canvas.Invalidate();

            _canvas.Paint += Canvas_Paint;

            _timer = new System.Windows.Forms.Timer { Interval = 16 };
            _timer.Tick += (s, e) => _engine.Tick();
            _timer.Start();

            // Музыка уже открыта синхронно в SoundManager — просто запускаем
            _engine.Sound.SetMusicVolume(GameSettings.Instance.MusicVolume);
            _engine.Sound.StartMusic();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);

            if (_hud != null)
            {
                _hud.Left = ClientSize.Width - _hud.Width;
                _hud.Top = (ClientSize.Height - _hud.Height) / 2;
            }
            if (_recordsPanel != null)
            {
                _recordsPanel.Left = 0;
                _recordsPanel.Top = (ClientSize.Height - _recordsPanel.Height) / 2;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _timer.Stop();
            _engine.Dispose();
            base.OnFormClosing(e);
        }

        /// <summary>Формирует текст таблицы рекордов для левой панели.</summary>
        private string BuildRecordsText()
        {
            var list = Records.Load();
            if (list.Count == 0) return "Рекордов пока нет";

            var sb = new System.Text.StringBuilder();
            sb.AppendLine("ТАБЛИЦА РЕКОРДОВ:");
            for (int i = 0; i < list.Count; i++)
                sb.AppendLine($"  {i + 1}. {list[i]}");
            return sb.ToString();
        }

        /// <summary>Создаёт все элементы интерфейса: канвас, HUD, меню, паузу, панель рекордов.</summary>
        private void BuildUi()
        {
            _canvas = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Color.Black };
            Controls.Add(_canvas);

            _hud = new Panel
            {
                Size = new Size(220, 320),
                BackColor = Color.FromArgb(180, 0, 0, 0),
                Visible = false
            };
            Controls.Add(_hud);
            _hud.BringToFront();
            _hud.Left = ClientSize.Width - _hud.Width;
            _hud.Top = (ClientSize.Height - _hud.Height) / 2;

            int y = 16;
            _hud.Controls.Add(MakeLabel("СЧЁТ", 10, y)); y += 24;
            _scoreValue = MakeValue("0", 10, y); _hud.Controls.Add(_scoreValue); y += 52;

            _hud.Controls.Add(MakeLabel("ЖИЗНИ", 10, y)); y += 24;
            _livesValue = MakeValue("3", 10, y); _hud.Controls.Add(_livesValue); y += 52;

            _hud.Controls.Add(MakeLabel("УРОВЕНЬ", 10, y)); y += 24;
            _levelValue = MakeValue("", 10, y); _hud.Controls.Add(_levelValue);

            _overlay = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(230, 0, 0, 0)
            };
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

            var stack = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Width = 480,
                BackColor = Color.Transparent,
                Anchor = AnchorStyles.None
            };
            center.Controls.Add(stack, 0, 0);

            _overlayTitle = new Label
            {
                Text = "PAC-MAN",
                ForeColor = Color.Yellow,
                Font = new Font("Segoe UI", 44, FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(480, 100),
                Location = new Point(0, 0)
            };
            stack.Controls.Add(_overlayTitle);

            _overlayHint = new Label
            {
                Text = "Стрелки / WASD — движение",
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 13),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(480, 70),
                Location = new Point(0, 110)
            };
            stack.Controls.Add(_overlayHint);

            y = 200;
            y = AddSlider(stack, "Скорость Пакмана", 3, 8, 6, 0, y, out _pacSpeed);
            y = AddSlider(stack, "Скорость призраков", 2, 7, 5, 0, y, out _ghostSpeed);
            y = AddSlider(stack, "Громкость музыки", 0, 10, 6, 0, y, out _volume);
            y += 10;

            _pacSpeed.ValueChanged += (s, e) => ApplySettings();
            _ghostSpeed.ValueChanged += (s, e) => ApplySettings();
            _volume.ValueChanged += (s, e) => ApplySettings();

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

            _recordsPanel = new Panel
            {
                Size = new Size(280, 280),
                BackColor = Color.FromArgb(180, 0, 0, 0),
                Left = 0,
                Top = (ClientSize.Height - 280) / 2
            };
            _overlay.Controls.Add(_recordsPanel);
            _recordsPanel.BringToFront();

            _recordsLabel = new Label
            {
                Text = BuildRecordsText(),
                ForeColor = Color.Yellow,
                Font = new Font("Segoe UI", 12),
                AutoSize = false,
                Size = new Size(260, 200),
                Location = new Point(10, 10),
                TextAlign = ContentAlignment.TopLeft
            };
            _recordsPanel.Controls.Add(_recordsLabel);

            _clearRecordsBtn = new Button
            {
                Text = "Сбросить рекорды",
                Size = new Size(240, 34),
                Location = new Point(20, 230),
                Font = new Font("Segoe UI", 10, FontStyle.Regular),
                BackColor = Color.FromArgb(60, 60, 60),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _clearRecordsBtn.Click += (s, e) =>
            {
                Records.Clear();
                _recordsLabel.Text = BuildRecordsText();
            };
            _recordsPanel.Controls.Add(_clearRecordsBtn);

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
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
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

            int py = 70;

            _pauseResumeBtn = new Button
            {
                Text = "ПРОДОЛЖИТЬ",
                Size = new Size(340, 44),
                Location = new Point(0, py),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(25, 25, 166),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseResumeBtn.Click += (s, e) => TogglePause();
            pauseStack.Controls.Add(_pauseResumeBtn);
            py += 52;

            _pauseMenuBtn = new Button
            {
                Text = "В МЕНЮ",
                Size = new Size(340, 44),
                Location = new Point(0, py),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(50, 50, 80),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseMenuBtn.Click += (s, e) => ReturnToMenu();
            pauseStack.Controls.Add(_pauseMenuBtn);
            py += 52;

            _pauseExitBtn = new Button
            {
                Text = "ВЫХОД",
                Size = new Size(340, 44),
                Location = new Point(0, py),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                BackColor = Color.FromArgb(120, 20, 20),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _pauseExitBtn.Click += (s, e) => Close();
            pauseStack.Controls.Add(_pauseExitBtn);
            py += 52;

            pauseStack.Height = py;
        }

        /// <summary>Создаёт жёлтую подпись HUD.</summary>
        private Label MakeLabel(string t, int x, int y) => new Label
        {
            Text = t,
            ForeColor = Color.Yellow,
            Font = new Font("Segoe UI", 12, FontStyle.Regular),
            Location = new Point(x, y),
            Size = new Size(200, 20),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false
        };

        /// <summary>Создаёт белое значение HUD крупным шрифтом.</summary>
        private Label MakeValue(string t, int x, int y) => new Label
        {
            Text = t,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 24, FontStyle.Bold),
            Location = new Point(x, y),
            Size = new Size(200, 40),
            TextAlign = ContentAlignment.MiddleCenter,
            AutoSize = false
        };

        /// <summary>Добавляет подпись и слайдер в указанный контейнер.</summary>
        private int AddSlider(Control parent, string label, int min, int max, int val, int x, int y, out StylishTrackBar tb)
        {
            parent.Controls.Add(new Label
            {
                Text = label,
                ForeColor = Color.FromArgb(220, 220, 220),
                Font = new Font("Segoe UI", 11),
                AutoSize = true,
                Location = new Point(x, y)
            });
            y += 24;

            var s = new StylishTrackBar
            {
                Minimum = min,
                Maximum = max,
                Location = new Point(x, y),
                Size = new Size(460, 40)
            };
            parent.Controls.Add(s);
            s.Value = val;

            tb = s;
            return y + 46;
        }

        /// <summary>Применяет настройки со слайдеров к движку и звуку.</summary>
        private void ApplySettings()
        {
            GameSettings.Instance.PacSpeed = _pacSpeed.Value;
            GameSettings.Instance.GhostSpeed = _ghostSpeed.Value;
            GameSettings.Instance.MusicVolume = _volume.Value / 10.0;

            double v = GameSettings.Instance.MusicVolume;
            if (_engine != null && _engine.IsRunning) v *= GameVolumeFactor;
            _engine?.Sound.SetMusicVolume(v);
        }

        private void StartClick(object sender, EventArgs e) => StartGame();

        /// <summary>Переключает паузу: ставит/снимает игру и показывает/скрывает оверлей паузы.</summary>
        private void TogglePause()
        {
            if (_engine == null || !_engine.IsRunning) return;

            if (!_engine.IsPaused)
            {
                _engine.Pause();
                _pauseOverlay.Visible = true;
                _pauseOverlay.BringToFront();
                _hud.Visible = true;
                _hud.BringToFront();
            }
            else
            {
                _engine.Resume();
                _pauseOverlay.Visible = false;
                _hud.Visible = true;
                _hud.BringToFront();
            }

            ActiveControl = null;
            Focus();
        }

        /// <summary>Возвращает игру в главное меню и восстанавливает громкость меню.</summary>
        private void ReturnToMenu()
        {
            if (_engine == null) return;

            _engine.Resume();
            _engine.StopGame();

            _heldKeys.Clear();
            _lastHeldDir = Direction.None;

            _pauseOverlay.Visible = false;
            _overlay.Visible = true;
            _overlay.BringToFront();

            _startBtn.Visible = false;
            _restartBtn.Visible = false;

            _scoreValue.Text = "0";
            _livesValue.Text = "3";
            _levelValue.Text = "";
            _hud.Visible = false;

            _engine.Sound.SetMusicVolume(GameSettings.Instance.MusicVolume);
            _engine.Sound.StartMusic();

            if (_recordsLabel != null) _recordsLabel.Text = BuildRecordsText();

            ActiveControl = null;
            Focus();
        }

        /// <summary>Запускает новую игру: скрывает меню, применяет настройки, запускает движок и музыку.</summary>
        private void StartGame()
        {
            ApplySettings();

            _heldKeys.Clear();
            _lastHeldDir = Direction.None;

            _overlay.Visible = false;
            _pauseOverlay.Visible = false;

            // В игре звук в 2 раза тише
            _engine.Sound.SetMusicVolume(GameSettings.Instance.MusicVolume * GameVolumeFactor);
            _engine.Sound.StartMusic();

            _engine.Start();
            _canvas.Invalidate();
            _hud.Visible = true;
            _scoreValue.Text = "0";
            _livesValue.Text = "3";
            _levelValue.Text = _engine.EndlessMode ? "∞" : "1";

            ActiveControl = null;
            Focus();
        }

        /// <summary>Обработчик проигрыша: показывает экран «Игра окончена» и сохраняет рекорд.</summary>
        private void OnGameOver(int score)
        {
            _hud.Visible = true;
            _pauseOverlay.Visible = false;
            _overlayTitle.Font = new Font("Segoe UI", 36, FontStyle.Bold);
            _overlayTitle.Text = "ИГРА ОКОНЧЕНА";
            _overlayHint.Text = $"Счёт: {score}\r\nНажмите «Заново»";
            _overlay.Visible = true;
            _overlay.BringToFront();
            _startBtn.Visible = false;
            _restartBtn.Visible = true;

            Records.Add(score);
            if (_recordsLabel != null) _recordsLabel.Text = BuildRecordsText();
        }

        /// <summary>Обработчик победы: показывает экран «Победа!» и сохраняет рекорд.</summary>
        private void OnGameWon(int score)
        {
            _hud.Visible = true;
            _pauseOverlay.Visible = false;
            _overlayTitle.Font = new Font("Segoe UI", 36, FontStyle.Bold);
            _overlayTitle.Text = "ПОБЕДА!";
            _overlayHint.Text = $"Все уровни пройдены!\r\nВаш счёт: {score}";
            _overlay.Visible = true;
            _overlay.BringToFront();
            _startBtn.Visible = false;
            _restartBtn.Visible = true;

            Records.Add(score);
            if (_recordsLabel != null) _recordsLabel.Text = BuildRecordsText();
        }

        /// <summary>Отрисовка канваса: масштабирует мир и вызывает GameEngine.Draw.</summary>
        private void Canvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.ResetTransform();
            g.Clear(Color.Black);
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_engine == null) return;
            if (_canvas.ClientSize.Width <= 0 || _canvas.ClientSize.Height <= 0) return;

            float worldW = _engine.WorldW;
            float worldH = _engine.WorldH;
            if (worldW <= 0 || worldH <= 0) return;

            const float margin = 10f;
            float availW = _canvas.ClientSize.Width - margin * 2;
            float availH = _canvas.ClientSize.Height - margin * 2;
            if (availW <= 0 || availH <= 0) return;

            float sx = availW / worldW;
            float sy = availH / worldH;
            float s = Math.Min(sx, sy);

            float ox = margin + (availW - worldW * s) / 2f;
            float oy = margin + (availH - worldH * s) / 2f;

            g.TranslateTransform(ox, oy);
            g.ScaleTransform(s, s);

            _engine.Draw(g);
            g.ResetTransform();
        }

        /// <summary>Переводит нажатую клавишу в направление движения.</summary>
        private static Direction KeyToDir(Keys k)
        {
            switch (k)
            {
                case Keys.Left: case Keys.A: return Direction.Left;
                case Keys.Right: case Keys.D: return Direction.Right;
                case Keys.Up: case Keys.W: return Direction.Up;
                case Keys.Down: case Keys.S: return Direction.Down;
                default: return Direction.None;
            }
        }

        /// <summary>Обработка нажатия клавиш: Esc — пауза, стрелки/WASD — движение.</summary>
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

            Direction d = KeyToDir(e.KeyCode);
            if (d == Direction.None) return;
            e.Handled = true;

            if (!_heldKeys.Add(e.KeyCode)) return;

            _lastHeldDir = d;
            _engine.SetDirection(d);
        }

        /// <summary>Обработка отпускания клавиш: останавливает Пакмана или продолжает движение по другой зажатой клавише.</summary>
        private void GameForm_KeyUp(object sender, KeyEventArgs e)
        {
            if (_engine == null) return;

            Direction d = KeyToDir(e.KeyCode);
            if (d == Direction.None) return;

            _heldKeys.Remove(e.KeyCode);

            Direction remaining = Direction.None;
            foreach (var k in _heldKeys)
            {
                var dir = KeyToDir(k);
                if (dir != Direction.None) { remaining = dir; break; }
            }

            if (remaining == Direction.None)
            {
                _lastHeldDir = Direction.None;
                _engine.StopPac();
            }
            else if (_lastHeldDir == d)
            {
                _lastHeldDir = remaining;
                _engine.SetDirection(remaining);
            }
        }
    }
}