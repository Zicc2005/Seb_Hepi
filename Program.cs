using System;
using System.Windows.Forms;
using SebFull.Core;

namespace SebFull
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            using (var guard = new SingleInstanceGuard())
            {
                if (!guard.IsPrimaryInstance)
                {
                    guard.SignalPrimaryAndExit();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MasterContext(guard));
            }
        }
    }
}
