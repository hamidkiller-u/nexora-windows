using System;

namespace Nexora.Core.Connection;

public sealed record RetryPolicy
{
	public TimeSpan InitialDelay { get; init; } = TimeSpan.FromSeconds(2L);

	public TimeSpan MaxDelay { get; init; } = TimeSpan.FromMinutes(2L);

	public double BackoffFactor { get; init; } = 2.0;

	public int MaxAttempts { get; init; } = 5;

	public double JitterRatio { get; init; } = 0.2;

	public static readonly RetryPolicy Default = new RetryPolicy();

	public static readonly RetryPolicy None = new RetryPolicy
	{
		MaxAttempts = 0
	};

	public bool TryGetDelay(int attempt, double jitterSample, out TimeSpan delay)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1, "attempt");
		if ((jitterSample < 0.0 || jitterSample >= 1.0) ? true : false)
		{
			throw new ArgumentOutOfRangeException("jitterSample", jitterSample, "Jitter sample must be in [0, 1).");
		}
		if (attempt > MaxAttempts)
		{
			delay = TimeSpan.Zero;
			return false;
		}
		double num = Math.Pow(Math.Max(1.0, BackoffFactor), attempt - 1);
		double val = InitialDelay.TotalMilliseconds * num;
		val = Math.Min(val, MaxDelay.TotalMilliseconds);
		double num2 = val * Math.Clamp(JitterRatio, 0.0, 1.0) * jitterSample;
		delay = TimeSpan.FromMilliseconds(val + num2);
		return true;
	}

	public bool TryGetDelay(int attempt, out TimeSpan delay)
	{
		return TryGetDelay(attempt, Random.Shared.NextDouble(), out delay);
	}
}
