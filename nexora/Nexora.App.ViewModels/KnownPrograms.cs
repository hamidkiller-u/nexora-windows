using System;
using System.Collections.Generic;

namespace Nexora.App.ViewModels;

public static class KnownPrograms
{
	private static readonly Dictionary<string, (string Name, ProgramKind Kind)> Table = new Dictionary<string, (string, ProgramKind)>(StringComparer.OrdinalIgnoreCase)
	{
		["chrome.exe"] = ("Google Chrome", ProgramKind.Browser),
		["msedge.exe"] = ("Microsoft Edge", ProgramKind.Browser),
		["firefox.exe"] = ("Firefox", ProgramKind.Browser),
		["brave.exe"] = ("Brave", ProgramKind.Browser),
		["opera.exe"] = ("Opera", ProgramKind.Browser),
		["opera_gx.exe"] = ("Opera GX", ProgramKind.Browser),
		["vivaldi.exe"] = ("Vivaldi", ProgramKind.Browser),
		["chromium.exe"] = ("Chromium", ProgramKind.Browser),
		["iexplore.exe"] = ("Internet Explorer", ProgramKind.Browser),
		["telegram.exe"] = ("Telegram", ProgramKind.Messaging),
		["discord.exe"] = ("Discord", ProgramKind.Messaging),
		["whatsapp.exe"] = ("WhatsApp", ProgramKind.Messaging),
		["slack.exe"] = ("Slack", ProgramKind.Messaging),
		["teams.exe"] = ("Microsoft Teams", ProgramKind.Messaging),
		["ms-teams.exe"] = ("Microsoft Teams", ProgramKind.Messaging),
		["skype.exe"] = ("Skype", ProgramKind.Messaging),
		["signal.exe"] = ("Signal", ProgramKind.Messaging),
		["eitaa.exe"] = ("Eitaa", ProgramKind.Messaging),
		["bale.exe"] = ("Bale", ProgramKind.Messaging),
		["spotify.exe"] = ("Spotify", ProgramKind.Video),
		["vlc.exe"] = ("VLC", ProgramKind.Video),
		["netflix.exe"] = ("Netflix", ProgramKind.Video),
		["potplayermini64.exe"] = ("PotPlayer", ProgramKind.Video),
		["obs64.exe"] = ("OBS Studio", ProgramKind.Video),
		["zoom.exe"] = ("Zoom", ProgramKind.Video),
		["steam.exe"] = ("Steam", ProgramKind.Game),
		["steamwebhelper.exe"] = ("Steam", ProgramKind.Game),
		["epicgameslauncher.exe"] = ("Epic Games", ProgramKind.Game),
		["battle.net.exe"] = ("Battle.net", ProgramKind.Game),
		["riotclientservices.exe"] = ("Riot Client", ProgramKind.Game),
		["origin.exe"] = ("EA app", ProgramKind.Game),
		["eadesktop.exe"] = ("EA app", ProgramKind.Game),
		["ubisoftconnect.exe"] = ("Ubisoft Connect", ProgramKind.Game),
		["upc.exe"] = ("Ubisoft Connect", ProgramKind.Game),
		["gog galaxy.exe"] = ("GOG Galaxy", ProgramKind.Game),
		["minecraft.exe"] = ("Minecraft", ProgramKind.Game),
		["idman.exe"] = ("Internet Download Manager", ProgramKind.Download),
		["qbittorrent.exe"] = ("qBittorrent", ProgramKind.Download),
		["utorrent.exe"] = ("uTorrent", ProgramKind.Download),
		["transmission-qt.exe"] = ("Transmission", ProgramKind.Download),
		["aria2c.exe"] = ("aria2", ProgramKind.Download),
		["curl.exe"] = ("curl", ProgramKind.Download),
		["wget.exe"] = ("wget", ProgramKind.Download),
		["winstore.app.exe"] = ("Microsoft Store", ProgramKind.Store),
		["updater.exe"] = ("An updater", ProgramKind.Store),
		["googleupdate.exe"] = ("Google Update", ProgramKind.Store),
		["onedrive.exe"] = ("OneDrive", ProgramKind.Store),
		["dropbox.exe"] = ("Dropbox", ProgramKind.Store),
		["code.exe"] = ("Visual Studio Code", ProgramKind.Developer),
		["devenv.exe"] = ("Visual Studio", ProgramKind.Developer),
		["git.exe"] = ("Git", ProgramKind.Developer),
		["node.exe"] = ("Node.js", ProgramKind.Developer),
		["python.exe"] = ("Python", ProgramKind.Developer),
		["dotnet.exe"] = (".NET", ProgramKind.Developer),
		["docker.exe"] = ("Docker", ProgramKind.Developer),
		["powershell.exe"] = ("PowerShell", ProgramKind.Developer),
		["pwsh.exe"] = ("PowerShell", ProgramKind.Developer),
		["svchost.exe"] = ("Windows services", ProgramKind.System),
		["system"] = ("Windows", ProgramKind.System),
		["searchapp.exe"] = ("Windows Search", ProgramKind.System),
		["explorer.exe"] = ("Windows Explorer", ProgramKind.System),
		["backgroundtaskhost.exe"] = ("A background task", ProgramKind.System),
		["wuauclt.exe"] = ("Windows Update", ProgramKind.System),
		["usocoreworker.exe"] = ("Windows Update", ProgramKind.System)
	};

	public static string NameOf(string process)
	{
		if (!Table.TryGetValue(process, out (string, ProgramKind) value))
		{
			return process;
		}
		return value.Item1;
	}

	public static ProgramKind KindOf(string process)
	{
		if (!Table.TryGetValue(process, out (string, ProgramKind) value))
		{
			return ProgramKind.Unknown;
		}
		return value.Item2;
	}

	public static string GlyphOf(ProgramKind kind)
	{
		return kind switch
		{
			ProgramKind.Browser => "\ud83c\udf10", 
			ProgramKind.Messaging => "\ud83d\udcac", 
			ProgramKind.Video => "\ud83c\udfac", 
			ProgramKind.Game => "\ud83c\udfae", 
			ProgramKind.Download => "⬇", 
			ProgramKind.Store => "\ud83d\udce6", 
			ProgramKind.Developer => "⚙", 
			ProgramKind.System => "\ud83e\ude9f", 
			_ => "●", 
		};
	}

	public static string LabelKeyOf(ProgramKind kind)
	{
		return kind switch
		{
			ProgramKind.Browser => "Kind.Browser", 
			ProgramKind.Messaging => "Kind.Messaging", 
			ProgramKind.Video => "Kind.Video", 
			ProgramKind.Game => "Kind.Game", 
			ProgramKind.Download => "Kind.Download", 
			ProgramKind.Store => "Kind.Store", 
			ProgramKind.Developer => "Kind.Developer", 
			ProgramKind.System => "Kind.System", 
			_ => "Kind.Unknown", 
		};
	}
}
