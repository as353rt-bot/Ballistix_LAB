using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Armorsan.Physics;
using Armorsan.UI;

namespace Armorsan
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try
            {
                SetProcessDPIAware();
            }
            catch
            {
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                PhysicsCatalogValidator.ValidateAllOrThrow();
            }
            catch (PhysicsValidationException ex)
            {
                MessageBox.Show(ex.Message, "Ошибка валидации физических каталогов", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Application.Run(new MainForm());
        }
    }
}
