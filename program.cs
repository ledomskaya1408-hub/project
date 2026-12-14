using System;
using System.Windows.Forms;

namespace CatFishGame
{
    // Точка входа приложения. Экран результатов находится в ResultsForm.cs.
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            ApplicationConfiguration.Initialize();
            Application.Run(new MenuForm());
        }
    }
}
