namespace CoreBridge.Application.OwnerPanel;

public sealed class OwnerPanelOptions
{
    public int SessionMinutes { get; set; } = 480;
    public string CookieName { get; set; } = "hermes_owner_session";
    public bool ForceSecureCookie { get; set; }
    public int LoginPermitLimit { get; set; } = 10;
    public int LoginWindowMinutes { get; set; } = 5;
}
