using System;
using System.Windows.Forms;
using PacMan_Melnikov;

namespace PacMan_Melnikov
{
    static class Program
    {
        /// <summary>
        /// Start GameForm
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new GameForm());
        }
    }
}