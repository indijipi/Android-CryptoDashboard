using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace CryptoFolio.App.Controls;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is not true;
}

/// <summary>false ↔ 0, true ↔ 1 (onglet sélectionné).</summary>
public sealed class BoolToIndexConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? 1 : 0;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value is 1;
}

/// <summary>Visible si la chaîne n'est pas vide.</summary>
public sealed class TextToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        string.IsNullOrWhiteSpace(value as string) ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Texte français → texte de la langue active (valeurs enregistrées en base, ex. type de wallet).</summary>
public sealed class LocConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string s ? CryptoFolio.Core.Localization.Loc.T(s) : value;
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Nombre signé → couleur du thème (vert si positif, rouge si négatif, texte sinon).</summary>
public sealed class ToneBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        double d => ViewModels.Tone.Of(d),
        decimal m => ViewModels.Tone.Of(m),
        _ => ViewModels.Tone.Neutral,
    };
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}