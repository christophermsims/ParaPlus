namespace ParaPlus.Windows
{
    internal static class Program
    {
        internal static Icon AppIcon { get; } = LoadApplicationIcon();

        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            Application.Run(new frmMain());
        }

        private static Icon LoadApplicationIcon()
        {
            using var source = typeof(Program).Assembly.GetManifestResourceStream("ParaPlus.ApplicationIcon")
                ?? throw new InvalidOperationException("The ParaPlus application icon is missing.");
            using var icon = new Icon(source);
            return (Icon)icon.Clone();
        }
    }
}
