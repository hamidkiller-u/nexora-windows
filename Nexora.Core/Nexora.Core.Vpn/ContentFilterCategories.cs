using System;

namespace Nexora.Core.Vpn;

[Flags]
public enum ContentFilterCategories
{
	None = 0,
	Ads = 1,
	YouTubeAds = 4,
	AdultContent = 8,
	Malware = 0x10
}
