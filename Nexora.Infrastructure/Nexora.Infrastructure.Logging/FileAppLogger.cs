using System;
using System.CodeDom.Compiler;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;
using System.Threading;
using Nexora.Core.Abstractions;

namespace Nexora.Infrastructure.Logging;

public sealed class FileAppLogger : IAppLogger, IDisposable
{
	private const long MaxFileBytes = 2097152L;

	private readonly Lock _gate = new Lock();

	private readonly string _path;

	private bool _disposed;

	public bool Enabled { get; set; }

	public LogLevel MinimumLevel { get; set; }

	public FileAppLogger(bool enabled = false, LogLevel minimumLevel = LogLevel.Information)
	{
		Enabled = enabled;
		MinimumLevel = minimumLevel;
		_path = Path.Combine(AppPaths.LogDirectory, "nexora.log");
	}

	public void Log(LogLevel level, string message, Exception? exception = null)
	{
		if (_disposed || !Enabled || level < MinimumLevel)
		{
			return;
		}
		StringBuilder stringBuilder = new StringBuilder().Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(" [").Append(level.ToString().ToUpperInvariant())
			.Append("] ")
			.Append(Redact(message));
		if (exception != null)
		{
			stringBuilder.Append(" | ").Append(exception.GetType().Name).Append(": ")
				.Append(Redact(exception.Message));
			Exception innerException = exception.InnerException;
			int num = 0;
			while (innerException != null && num < 4)
			{
				stringBuilder.Append(" <- ").Append(innerException.GetType().Name).Append(": ")
					.Append(Redact(innerException.Message));
				innerException = innerException.InnerException;
				num++;
			}
		}
		stringBuilder.AppendLine();
		try
		{
			using (_gate.EnterScope())
			{
				RollIfTooLarge();
				File.AppendAllText(_path, stringBuilder.ToString(), Encoding.UTF8);
			}
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
	}

	private void RollIfTooLarge()
	{
		FileInfo fileInfo = new FileInfo(_path);
		if (!fileInfo.Exists || fileInfo.Length < 2097152)
		{
			return;
		}
		string text = _path + ".1";
		try
		{
			if (File.Exists(text))
			{
				File.Delete(text);
			}
			File.Move(_path, text);
		}
		catch (IOException)
		{
		}
	}

	internal static string Redact(string message)
	{
		if (string.IsNullOrEmpty(message))
		{
			return message;
		}
		message = ShareLinkPattern().Replace(message, "$1://[redacted]");
		message = UuidPattern().Replace(message, "[redacted-uuid]");
		message = SecretAssignmentPattern().Replace(message, "$1=[redacted]");
		message = AuthorizationHeaderPattern().Replace(message, "Authorization: [redacted]");
		return message;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
	private static Regex ShareLinkPattern()
	{
		return _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__ShareLinkPattern_0.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
	private static Regex UuidPattern()
	{
		return _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__UuidPattern_1.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
	private static Regex SecretAssignmentPattern()
	{
		return _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__SecretAssignmentPattern_2.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.14.37416")]
	private static Regex AuthorizationHeaderPattern()
	{
		return _003CRegexGenerator_g_003EF9200ED3BED686CBE55175C30CE6C686B7D8B8093B79102F0D61886F7F1C60886__AuthorizationHeaderPattern_3.Instance;
	}

	public void Dispose()
	{
		_disposed = true;
	}
}
