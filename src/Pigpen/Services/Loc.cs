using System.Globalization;
using System.Resources;
using System.Windows.Markup;

namespace Pigpen.Services;

/// <summary>All user-facing text comes from Resources/Strings.resx, so translation later is just adding a .resx.</summary>
public static class L
{
    private static readonly ResourceManager Manager = new("Pigpen.Resources.Strings", typeof(L).Assembly);

    public static string Get(string key) => Manager.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, Get(key), args);
}

/// <summary>XAML usage: <c>Text="{l:Loc Settings_Title}"</c>.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class LocExtension(string key) : MarkupExtension
{
    public LocExtension() : this(string.Empty) { }

    [ConstructorArgument("key")]
    public string Key { get; set; } = key;

    public override object ProvideValue(IServiceProvider serviceProvider) => L.Get(Key);
}
