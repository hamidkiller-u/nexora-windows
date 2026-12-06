using System;
using System.Text;

namespace Nexora.Core.Parsing;

public static class Base64Text
{
	public static bool TryDecodeUtf8(string? value, out string decoded)
	{
		decoded = string.Empty;
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		if (!TryDecodeBytes(value, out byte[] bytes))
		{
			return false;
		}
		try
		{
			decoded = Encoding.UTF8.GetString(bytes);
			return true;
		}
		catch (ArgumentException)
		{
			return false;
		}
	}

	public static bool TryDecodeBytes(string? value, out byte[] bytes)
	{
		bytes = Array.Empty<byte>();
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		string text = value.Replace("\r", string.Empty, StringComparison.Ordinal).Replace("\n", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal)
			.Trim();
		if (text.Length == 0)
		{
			return false;
		}
		text = text.Replace('-', '+').Replace('_', '/');
		int num = text.Length % 4;
		switch (num)
		{
		case 1:
			return false;
		default:
			text = text.PadRight(text.Length + (4 - num), '=');
			break;
		case 0:
			break;
		}
		try
		{
			bytes = Convert.FromBase64String(text);
			return true;
		}
		catch (FormatException)
		{
			return false;
		}
	}

	public static bool LooksLikeBase64(string? value)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return false;
		}
		if (value.TrimStart().Contains("://", StringComparison.Ordinal))
		{
			return false;
		}
		foreach (char c in value)
		{
			bool flag = char.IsAsciiLetterOrDigit(c);
			if (!flag)
			{
				bool flag2;
				switch (c)
				{
				case '\n':
				case '\r':
				case '+':
				case '-':
				case '/':
				case '=':
				case '_':
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			if (!flag)
			{
				return false;
			}
		}
		return true;
	}
}
