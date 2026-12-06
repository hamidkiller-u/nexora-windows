using System.CodeDom.Compiler;
using System.Runtime.CompilerServices;

namespace System.Text.RegularExpressions.Generated;

[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
[SkipLocalsInit]
internal sealed class _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__AuthorizationHeaderPattern_3 : Regex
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
				if (num <= inputSpan.Length - 15)
				{
					int num2 = inputSpan.Slice(num).IndexOfAny(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_indexOfString_authorization_OrdinalIgnoreCase);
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
				ReadOnlySpan<char> span = inputSpan.Slice(num);
				if ((uint)span.Length < 13u || !span.StartsWith("authorization", StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
				int i;
				for (i = 13; (uint)i < (uint)span.Length && char.IsWhiteSpace(span[i]); i++)
				{
				}
				span = span.Slice(i);
				num += i;
				if (span.IsEmpty || span[0] != ':')
				{
					return false;
				}
				num++;
				span = inputSpan.Slice(num);
				num2 = num;
				int j;
				for (j = 0; (uint)j < (uint)span.Length && char.IsWhiteSpace(span[j]); j++)
				{
				}
				span = span.Slice(j);
				num += j;
				num3 = num;
				int num4;
				while (true)
				{
					num4 = span.IndexOfAny('\n', '\r');
					if (num4 < 0)
					{
						num4 = span.Length;
					}
					if (num4 != 0)
					{
						break;
					}
					if (_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_hasTimeout)
					{
						CheckTimeout();
					}
					if (num2 >= num3 || (num3 = inputSpan.Slice(num2, num3 - num2).LastIndexOfAnyExcept('\n', '\r')) < 0)
					{
						return false;
					}
					num3 += num2;
					num = num3;
					span = inputSpan.Slice(num);
				}
				span = span.Slice(num4);
				Capture(0, start, runtextpos = num + num4);
				return true;
			}
		}

		protected override RegexRunner CreateInstance()
		{
			return new Runner();
		}
	}

	internal static readonly _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__AuthorizationHeaderPattern_3 Instance = new _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__AuthorizationHeaderPattern_3();

	private _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__AuthorizationHeaderPattern_3()
	{
		pattern = "Authorization\\s*:\\s*[^\\r\\n]+";
		roptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
		Regex.ValidateMatchTimeout(_003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout);
		internalMatchTimeout = _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__Utilities.s_defaultTimeout;
		factory = new RunnerFactory();
		capsize = 1;
	}
}
