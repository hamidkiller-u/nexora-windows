using System.Buffers;
using System.CodeDom.Compiler;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
internal static class _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities
{
	internal static readonly TimeSpan s_defaultTimeout = ((AppContext.GetData("REGEX_DEFAULT_MATCH_TIMEOUT") is TimeSpan timeSpan) ? timeSpan : Regex.InfiniteMatchTimeout);

	internal static readonly bool s_hasTimeout = s_defaultTimeout != Regex.InfiniteMatchTimeout;

	private const int WordCategoriesMask = 262463;

	internal static readonly SearchValues<string> s_indexOfAnyStrings_OrdinalIgnoreCase_27873BA9109273DE017D6F61025C6BC168D452150C7405EA6EA53CA2F15CA4CD;

	internal static readonly SearchValues<string> s_indexOfAnyStrings_OrdinalIgnoreCase_5F880FCC834B058F0AE71066B3480BEABF9F8F978FE1A7B469F62349EA9D8F04;

	internal static readonly SearchValues<string> s_indexOfString_authorization_OrdinalIgnoreCase;

	private static ReadOnlySpan<byte> WordCharBitmap => new byte[16]
	{
		0, 0, 0, 0, 0, 0, 255, 3, 254, 255,
		255, 135, 254, 255, 255, 7
	};

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	internal static bool IsBoundaryWordChar(char ch)
	{
		ReadOnlySpan<byte> wordCharBitmap = WordCharBitmap;
		int num = (int)ch >> 3;
		if ((uint)num < (uint)wordCharBitmap.Length)
		{
			return (wordCharBitmap[num] & (1 << (ch & 7))) != 0;
		}
		bool flag = (0x4013F & (1 << (int)CharUnicodeInfo.GetUnicodeCategory(ch))) != 0;
		if (!flag)
		{
			bool flag2 = ((ch == '\u200c' || ch == '\u200d') ? true : false);
			flag = flag2;
		}
		return flag;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	internal static bool IsPostWordCharBoundary(ReadOnlySpan<char> inputSpan, int index)
	{
		if ((uint)index < (uint)inputSpan.Length)
		{
			return !IsBoundaryWordChar(inputSpan[index]);
		}
		return true;
	}

	[MethodImpl(MethodImplOptions.AggressiveInlining)]
	internal static bool IsPreWordCharBoundary(ReadOnlySpan<char> inputSpan, int index)
	{
		int num = index - 1;
		if ((uint)num < (uint)inputSpan.Length)
		{
			return !IsBoundaryWordChar(inputSpan[num]);
		}
		return true;
	}

	static _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities()
	{
		InlineArray9<string> buffer = default;
		buffer[0] = "password";
		buffer[1] = "passwd";
		buffer[2] = "pwd";
		buffer[3] = "to";
		buffer[4] = "secret";
		buffer[5] = "api";
		buffer[6] = "licen";
		buffer[7] = "uuid";
		buffer[8] = "credenti";
		s_indexOfAnyStrings_OrdinalIgnoreCase_27873BA9109273DE017D6F61025C6BC168D452150C7405EA6EA53CA2F15CA4CD = SearchValues.Create(buffer, StringComparison.OrdinalIgnoreCase);
		InlineArray7<string> buffer2 = default;
		buffer2[0] = "vless";
		buffer2[1] = "vmess";
		buffer2[2] = "trojan";
		buffer2[3] = "ss";
		buffer2[4] = "ssr";
		buffer2[5] = "hysteria";
		buffer2[6] = "tuic";
		s_indexOfAnyStrings_OrdinalIgnoreCase_5F880FCC834B058F0AE71066B3480BEABF9F8F978FE1A7B469F62349EA9D8F04 = SearchValues.Create(buffer2, StringComparison.OrdinalIgnoreCase);
		s_indexOfString_authorization_OrdinalIgnoreCase = SearchValues.Create(new ReadOnlySpan<string>("authorization"), StringComparison.OrdinalIgnoreCase);
	}
}
