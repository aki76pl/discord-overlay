namespace DiscordOverlay;

/// <summary>Osoba na kanale głosowym Discorda.</summary>
public sealed class ClientInfo
{
    public int Id;
    /// <summary>„discord:&lt;id użytkownika&gt;”.</summary>
    public string Uid = "";
    public string Nickname = "";
    public int ChannelId;
    public bool Talking;
    public bool InputMuted;
    public bool OutputMuted;
    /// <summary>Hash awatara z Discorda ("" = brak).</summary>
    public string Avatar = "";

    public ClientInfo Copy() => (ClientInfo)MemberwiseClone();
}

public enum NoticeKind { Join, Leave, Info, Message }

/// <param name="Speech">Tekst dla lektora (krótszy, bez „(a)”); null = jak Text.</param>
public sealed record Notice(string Text, NoticeKind Kind, ClientInfo? Who = null, string? Speech = null);

/// <summary>Kanał głosowy Discorda, na którym jesteś.</summary>
public sealed record ServerView(
    int ConnectionId,
    string Server,                 // „Discord · serwer” albo „Discord”
    string Channel,
    List<ClientInfo> Members,
    int MyId,
    bool MyInputMuted,
    bool MyOutputMuted);

/// <summary>Stan do narysowania: pusty = nie jesteś na kanale głosowym.</summary>
/// <param name="Idle">Tekst, gdy nie ma kanału (np. „Discord: nie jesteś na kanale głosowym”); null = „brak połączenia”.</param>
public sealed record OverlayState(List<ServerView> Servers, string? Idle = null)
{
    public static readonly OverlayState Disconnected = new(new List<ServerView>());

    public ServerView? Active => Servers.FirstOrDefault();
    /// <summary>null = brak połączenia.</summary>
    public string? Channel => Active?.Channel;
    public List<ClientInfo> Members => Active?.Members ?? new();
    public int MyId => Active?.MyId ?? 0;
    public bool MyInputMuted => Active?.MyInputMuted ?? false;
    public bool MyOutputMuted => Active?.MyOutputMuted ?? false;
}
