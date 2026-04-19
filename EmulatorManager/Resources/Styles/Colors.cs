using Microsoft.Maui.Graphics;

namespace EmulatorManager.Resources.Styles;

public class Colors : ResourceDictionary
{
    public Colors()
    {
        Add("Primary", Color.FromArgb("#8839ef"));
        Add("PrimaryLight", Color.FromArgb("#a96ef2"));
        Add("PrimaryDark", Color.FromArgb("#6d2ed4"));
        Add("BackgroundDark", Color.FromArgb("#0D1117"));
        Add("SurfaceDark", Color.FromArgb("#161B22"));
        Add("SurfaceVariant", Color.FromArgb("#21262D"));
        Add("SurfaceVariantHover", Color.FromArgb("#2d333b"));
        Add("OnSurfaceVariant", Color.FromArgb("#8B949E"));
        Add("TextPrimary", Color.FromArgb("#FFFFFF"));
        Add("TextSecondary", Color.FromArgb("#8B949E"));
        Add("Success", Color.FromArgb("#3FB950"));
        Add("Warning", Color.FromArgb("#F0883E"));
        Add("Error", Color.FromArgb("#F85149"));
        Add("Border", Color.FromArgb("#30363D"));
        Add("Divider", Color.FromArgb("#21262D"));
        Add("StatusOnline", Color.FromArgb("#3FB950"));
        Add("StatusOffline", Color.FromArgb("#8B949E"));
        Add("StatusPending", Color.FromArgb("#F0883E"));
        Add("StatusError", Color.FromArgb("#F85149"));
    }
}
