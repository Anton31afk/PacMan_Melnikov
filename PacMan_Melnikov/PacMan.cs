using System;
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
        public double PacSpeed { get; set; } = 6.0;
        public double GhostSpeed { get; set; } = 5.0;
        public double MusicVolume { get; set; } = 0.5;
    }

}