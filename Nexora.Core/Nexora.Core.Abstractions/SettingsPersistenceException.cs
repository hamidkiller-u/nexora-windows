using System;
using System.IO;

namespace Nexora.Core.Abstractions;

public sealed class SettingsPersistenceException(string message, Exception innerException) : IOException(message, innerException) { }
