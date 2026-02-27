using System;
using System.Windows.Forms;

namespace BasicDemo
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            using (FrmStartup splash = new FrmStartup())
            {
                splash.ShowDialog();
            }
            Application.Run(new MainForm());
        }
    }
}
