namespace LinguaTray;

internal static class Program
{
    private const string WindowTitle = "简译翻译助手";

    [STAThread]
    private static void Main()
    {
        using var instance = new Mutex(initiallyOwned: true, @"Local\LinguaTray.Singleton", out var createdNew);
        if (!createdNew)
        {
            for (var attempt = 0; attempt < 12; attempt++)
            {
                var existing = NativeMethods.FindWindow(null, WindowTitle);
                if (existing != IntPtr.Zero)
                {
                    NativeMethods.PostMessage(existing, NativeMethods.WmShowTranslator, IntPtr.Zero, IntPtr.Zero);
                    NativeMethods.SetForegroundWindow(existing);
                    return;
                }

                Thread.Sleep(100);
            }

            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(WindowTitle));
    }
}
