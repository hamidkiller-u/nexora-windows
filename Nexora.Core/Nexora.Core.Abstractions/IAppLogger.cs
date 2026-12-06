using System;

namespace Nexora.Core.Abstractions;

public interface IAppLogger
{
	void Log(LogLevel level, string message, Exception? exception = null);
}
