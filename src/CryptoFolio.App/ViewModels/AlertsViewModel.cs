using CryptoFolio.App.Services;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

/// <summary>Onglet « Alertes » : interrupteur général, nouvelle alerte, liste (logique partagée avec Android dans AlertsBoard).</summary>
public sealed class AlertsViewModel(PortfolioService service, DisplayCurrency currency) : PageViewModel(service, currency)
{
    public AlertsBoard Board { get; } = new(service, currency);
    public string Explanation => AlertsBoard.Explanation;
    public string SwitchExplanation => AlertsBoard.SwitchExplanation;

    public override void Rebuild() => Board.Rebuild();
}
