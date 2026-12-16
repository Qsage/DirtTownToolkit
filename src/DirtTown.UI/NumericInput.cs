using System.Globalization;
using System.Windows.Controls;
namespace DirtTown.UI;
public static class NumericInput
{
    public static bool TryParse(string text,out double value) => DecimalInput.TryParse(text,out value);
    // Do not modify the text while the user is typing an incomplete number.
    public static void NormalizeOnBlur(TextBox box) => box.LostKeyboardFocus += (_,_) => {
        if(TryParse(box.Text,out var value)) {
            var normalized=value.ToString("R",CultureInfo.InvariantCulture);
            if(box.Text!=normalized)box.Text=normalized;
        }
    };
}
