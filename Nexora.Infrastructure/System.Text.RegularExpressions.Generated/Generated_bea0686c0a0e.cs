using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__ShareLinkPattern_0 : Regex
{
	private sealed class RunnerFactory : RegexRunnerFactory
	{
		private sealed class Runner : RegexRunner
		{
			protected override void Scan(ReadOnlySpan<char> inputSpan)
			{
				while (TryFindNextPossibleStartingPosition(inputSpan) && !TryMatchAtCurrentPosition(inputSpan) && runtextpos != inputSpan.Length)
				{
					runtextpos++;
					if (_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
				}
			}

			private bool TryFindNextPossibleStartingPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				if (num <= inputSpan.Length - 6)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_indexOfAnyStrings_OrdinalIgnoreCase_5F880FCC834B058F0AE71066B3480BEABF9F8F978FE1A7B469F62349EA9D8F04);
					if (num2 >= 0)
					{
						runtextpos = num + num2;
						return true;
					}
				}
				runtextpos = inputSpan.Length;
				return false;
			}

			private bool TryMatchAtCurrentPosition(ReadOnlySpan<char> inputSpan)
			{
				int num = runtextpos;
				int start = num;
				int num2 = 0;
				int num3 = 0;
				int num4 = 0;
				int num5 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (!_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.IsPreWordCharBoundary(inputSpan, num))
				{
					UncaptureUntil(0);
					return false;
				}
				num5 = num;
				num4 = num;
				num3 = Crawlpos();
				if ((uint)span.Length < 5u || !span.StartsWith("vless", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_006f;
				}
				num2 = 0;
				num += 5;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_00fd:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 2u || (span[0] | 0x20) != 115 || (span[1] | 0x20) != 115)
				{
					goto IL_0150;
				}
				num2 = 3;
				num += 2;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_0150:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 3u || !span.StartsWith("ssr", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_0197;
				}
				num2 = 4;
				num += 3;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_00b6:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 6u || !span.StartsWith("trojan", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_00fd;
				}
				num2 = 2;
				num += 6;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_028a:
				while (true)
				{
					Capture(1, num5, num);
					if (span.StartsWith("://"))
					{
						num += 3;
						span = inputSpan.Slice(num);
						int i;
						for (i = 0; (uint)i < (uint)span.Length && !char.IsWhiteSpace(span[i]); i++)
						{
						}
						if (i != 0)
						{
							span = span.Slice(i);
							Capture(0, start, runtextpos = num + i);
							return true;
						}
					}
					if (_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					switch (num2)
					{
					case 0:
						break;
					case 1:
						goto IL_00b6;
					case 2:
						goto IL_00fd;
					case 3:
						goto IL_0150;
					case 4:
						goto IL_0197;
					case 5:
						goto IL_0203;
					case 6:
						UncaptureUntil(0);
						return false;
					default:
						continue;
					}
					break;
				}
				goto IL_006f;
				IL_0197:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 8u || !span.StartsWith("hysteria", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_0203;
				}
				if ((uint)span.Length > 8u && span[8] == '2')
				{
					span = span.Slice(1);
					num++;
				}
				num2 = 5;
				num += 8;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_006f:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 5u || !span.StartsWith("vmess", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_00b6;
				}
				num2 = 1;
				num += 5;
				span = inputSpan.Slice(num);
				goto IL_028a;
				IL_0203:
				num = num4;
				span = inputSpan.Slice(num);
				UncaptureUntil(num3);
				if ((uint)span.Length < 4u || !span.StartsWith("tuic", StringComparison.OrdinalIgnoreCase))
				{
					UncaptureUntil(0);
					return false;
				}
				num2 = 6;
				num += 4;
				span = inputSpan.Slice(num);
				goto IL_028a;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int capturePosition)
				{
					while (Crawlpos() > capturePosition)
					{
						Uncapture();
					}
				}
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__ShareLinkPattern_0 Instance = new _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__ShareLinkPattern_0();

	private _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__ShareLinkPattern_0()
	{
		pattern = "\\b(vless|vmess|trojan|ss|ssr|hysteria2?|tuic)://\\S+";
		roptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
