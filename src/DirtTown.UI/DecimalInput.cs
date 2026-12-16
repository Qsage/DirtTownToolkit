using System.Globalization;
namespace DirtTown.UI;
public static class DecimalInput
{
    public static bool TryParse(string text,out double value) => double.TryParse(text.Trim().Replace(',', '.'),NumberStyles.Float,CultureInfo.InvariantCulture,out value) && double.IsFinite(value);
}
