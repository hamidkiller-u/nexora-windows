using System;
using System.Windows.Data;
using System.Windows.Markup;

namespace Nexora.App.Localization;

[MarkupExtensionReturnType(typeof(object))]
public sealed class StrExtension : MarkupExtension
{
	[ConstructorArgument("key")]
	public string Key { get; set; } = string.Empty;

	public StrExtension()
	{
	}

	public StrExtension(string key)
	{
		Key = key;
	}

	public override object ProvideValue(IServiceProvider serviceProvider)
	{
		return new Binding("[" + Key + "]")
		{
			Source = Strings.Current,
			Mode = BindingMode.OneWay
		}.ProvideValue(serviceProvider);
	}
}
