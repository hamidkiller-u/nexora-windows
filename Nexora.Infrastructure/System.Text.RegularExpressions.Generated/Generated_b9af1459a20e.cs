using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__SecretAssignmentPattern_2 : Regex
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
				if (num <= inputSpan.Length - 5)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_indexOfAnyStrings_OrdinalIgnoreCase_27873BA9109273DE017D6F61025C6BC168D452150C7405EA6EA53CA2F15CA4CD);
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
				int capturePosition = 0;
				int num5 = 0;
				int num6 = 0;
				int num7 = 0;
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if (!_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.IsPreWordCharBoundary(inputSpan, num))
				{
					UncaptureUntil(0);
					return false;
				}
				num7 = num;
				num5 = num;
				num4 = Crawlpos();
				if (!span.IsEmpty && (span[0] | 0x20) == 112)
				{
					num6 = num;
					capturePosition = Crawlpos();
					if ((uint)span.Length >= 5u && span.Slice(1).StartsWith("assw", StringComparison.OrdinalIgnoreCase) && (uint)span.Length >= 6u)
					{
						char c = span[5];
						if ((uint)c <= 79u)
						{
							if (c == 'D')
							{
								goto IL_0101;
							}
							if (c == 'O')
							{
								goto IL_00cd;
							}
						}
						else
						{
							if (c == 'd')
							{
								goto IL_0101;
							}
							if (c == 'o')
							{
								goto IL_00cd;
							}
						}
					}
					goto IL_0114;
				}
				goto IL_017d;
				IL_0413:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if ((uint)span.Length < 4u || !span.StartsWith("uuid", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_045b;
				}
				num2 = 5;
				num += 4;
				span = inputSpan.Slice(num);
				goto IL_04e5;
				IL_010f:
				num3 = 0;
				goto IL_0176;
				IL_0114:
				num = num6;
				span = inputSpan.Slice(num);
				UncaptureUntil(capturePosition);
				if ((uint)span.Length >= 3u && span.Slice(1).StartsWith("wd", StringComparison.OrdinalIgnoreCase))
				{
					num3 = 1;
					num += 3;
					span = inputSpan.Slice(num);
					goto IL_0176;
				}
				goto IL_017d;
				IL_030e:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				ulong num8;
				char c2;
				if ((uint)span.Length >= 7u && span.StartsWith("licen", StringComparison.OrdinalIgnoreCase) && (long)((ulong)(-9223231297218904064L << (int)(num8 = (uint)(span[5] - 67))) & (num8 - 64)) < 0L && (span[6] | 0x20) == 101)
				{
					if ((uint)span.Length > 7u && (((c2 = span[7]) == '-') | (c2 == '_')))
					{
						span = span.Slice(1);
						num++;
					}
					if ((uint)span.Length >= 10u && !((((c2 = span[7]) | 0x20) != 107) & (c2 != 'K')) && span.Slice(8).StartsWith("ey", StringComparison.OrdinalIgnoreCase))
					{
						num2 = 4;
						num += 10;
						span = inputSpan.Slice(num);
						goto IL_04e5;
					}
				}
				goto IL_0413;
				IL_017d:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if ((uint)span.Length < 5u || !span.StartsWith("to", StringComparison.OrdinalIgnoreCase) || ((((c2 = span[2]) | 0x20) != 107) & (c2 != 'K')) || !span.Slice(3).StartsWith("en", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_0202;
				}
				num2 = 1;
				num += 5;
				span = inputSpan.Slice(num);
				goto IL_04e5;
				IL_0176:
				num2 = 0;
				goto IL_04e5;
				IL_024a:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if ((uint)span.Length >= 3u && span.StartsWith("api", StringComparison.OrdinalIgnoreCase))
				{
					if ((uint)span.Length > 3u && (((c2 = span[3]) == '-') | (c2 == '_')))
					{
						span = span.Slice(1);
						num++;
					}
					if ((uint)span.Length >= 6u && !((((c2 = span[3]) | 0x20) != 107) & (c2 != 'K')) && span.Slice(4).StartsWith("ey", StringComparison.OrdinalIgnoreCase))
					{
						num2 = 3;
						num += 6;
						span = inputSpan.Slice(num);
						goto IL_04e5;
					}
				}
				goto IL_030e;
				IL_045b:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if ((uint)span.Length < 10u || !span.StartsWith("credential", StringComparison.OrdinalIgnoreCase))
				{
					UncaptureUntil(0);
					return false;
				}
				num2 = 6;
				num += 10;
				span = inputSpan.Slice(num);
				goto IL_04e5;
				IL_04e5:
				while (true)
				{
					Capture(1, num7, num);
					int i;
					for (i = 0; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
					{
					}
					span = span.Slice(i);
					num += i;
					if (!span.IsEmpty && !(((c2 = span[0]) != ':') & (c2 != '=')))
					{
						int j;
						for (j = 1; (uint)j < (uint)span.Length && char.IsWhiteSpace(span[j]); j++)
						{
						}
						span = span.Slice(j);
						num += j;
						int k;
						for (k = 0; (uint)k < (uint)span.Length && !char.IsWhiteSpace(span[k]); k++)
						{
						}
						if (k != 0)
						{
							span = span.Slice(k);
							Capture(0, start, runtextpos = num + k);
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
						goto IL_0202;
					case 2:
						goto IL_024a;
					case 3:
						goto IL_030e;
					case 4:
						goto IL_0413;
					case 5:
						goto IL_045b;
					case 6:
						UncaptureUntil(0);
						return false;
					default:
						continue;
					}
					break;
				}
				if (_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_hasTimeout)
				{
					CheckTimeout();
				}
				if (num3 == 0)
				{
					goto IL_0114;
				}
				if (num3 != 1)
				{
					goto IL_0176;
				}
				goto IL_017d;
				IL_0101:
				num += 6;
				span = inputSpan.Slice(num);
				goto IL_010f;
				IL_0202:
				num = num5;
				span = inputSpan.Slice(num);
				UncaptureUntil(num4);
				if ((uint)span.Length < 6u || !span.StartsWith("secret", StringComparison.OrdinalIgnoreCase))
				{
					goto IL_024a;
				}
				num2 = 2;
				num += 6;
				span = inputSpan.Slice(num);
				goto IL_04e5;
				IL_00cd:
				if ((uint)span.Length >= 8u && span.Slice(6).StartsWith("rd", StringComparison.OrdinalIgnoreCase))
				{
					num += 8;
					span = inputSpan.Slice(num);
					goto IL_010f;
				}
				goto IL_0114;
				[MethodImpl(MethodImplOptions.AggressiveInlining)]
				void UncaptureUntil(int num9)
				{
					while (Crawlpos() > num9)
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

	internal static readonly _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__SecretAssignmentPattern_2 Instance = new _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__SecretAssignmentPattern_2();

	private _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__SecretAssignmentPattern_2()
	{
		pattern = "\\b(password|passwd|pwd|token|secret|api[_-]?key|licen[cs]e[_-]?key|uuid|credential)\\s*[=:]\\s*\\S+";
		roptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 2;
	}
}
