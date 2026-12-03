namespace PhongApp;

public static class Program
{
    // 🔵 Intent: Custom entry point (EnableDefaultApplicationDefinition=false) so task 007 can run
    //    Velopack, the single-instance guard and the Generic Host before WPF starts.
    [STAThread]
    public static void Main()
    {
        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
