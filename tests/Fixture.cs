using System;
using System.IO;

// Harmless local launch target. Exercise the same ShellExecute path as a real entry.
internal static class Fixture
{
    [STAThread] static void Main()
    {
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixture.marker"),"ok");
    }
}
