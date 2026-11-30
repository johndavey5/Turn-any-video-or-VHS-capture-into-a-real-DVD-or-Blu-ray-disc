using System;
using System.Windows.Forms;

namespace VideoDiscMaker.Windows
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (Automation.TryRun(args)) return;
            Application.ThreadException += (s, e) =>
                MessageBox.Show(e.Exception.Message, "Video Disc Maker", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Application.Run(new MainForm());
        }
    }
}
