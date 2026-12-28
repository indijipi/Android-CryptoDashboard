using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.App.Views;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public static class TxKindInfo
{
    public static string Label(TxKind k) => k switch
    {
        TxKind.Buy => Loc.T("Achat"),
        TxKind.Sell => Loc.T("Vente"),
        TxKind.Swap => "Swap",
        TxKind.Transfer => Loc.T("Transfert"),
        TxKind.Reward => Loc.T("Récompense"),
        TxKind.Staking => "Staking",
        _ => k.ToString(),
    };

    public static Brush Brush(TxKind k) => k switch
    {
        TxKind.Buy => Tone.Positive,
        TxKind.Sell => Tone.Negative,
        TxKind.Swap => Tone.Accent,
        TxKind.Transfer => Tone.Dim,
        TxKind.Reward => Tone.Warning,
        TxKind.Staking => Tone.Staking,
        _ => Tone.Neutral,
    };

}

public sealed class TxRow
{
    public required Transaction Tx { get; init; }
    public DateTime Date => Tx.Date;
    public string DateText => Tx.Date.ToString(Loc.T("dd/MM/yyyy"), Fmt.Culture);
    public string Kind => TxKindInfo.Label(Tx.Kind);
    public Brush KindBrush => TxKindInfo.Brush(Tx.Kind);
    public string Description { get; init; } = "";
    public string Wallet { get; init; } = "";
    public decimal Value => Tx.ValueUsd;
    public string ValueText { get; init; } = "";
    public string UnitPriceText { get; init; } = "";
    public string FeeText { get; init; } = "";
    public string Note => Tx.Note ?? "";
}

public sealed partial class TransactionsViewModel(PortfolioService service, DisplayCurrency currency) : PageViewModel(service, currency)
{
    public static string AllAssets { get; } = Loc.T("Toutes les cryptos");
    public static string AllWallets { get; } = Loc.T("Tous les wallets");
    public static string AllKinds { get; } = Loc.T("Tous les types");

    [ObservableProperty] private IReadOnlyList<TxRow> _rows = [];
    [ObservableProperty] private TxRow? _selected;
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private IReadOnlyList<string> _assetFilters = [AllAssets];
    [ObservableProperty] private string _assetFilter = AllAssets;
    [ObservableProperty] private IReadOnlyList<string> _walletFilters = [AllWallets];
    [ObservableProperty] private string _walletFilter = AllWallets;
    [ObservableProperty] private string _kindFilter = AllKinds;
    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private IReadOnlyList<string> _warnings = [];

    public IReadOnlyList<string> KindFilters { get; } = [AllKinds, .. Enum.GetValues<TxKind>().Select(TxKindInfo.Label)];

    partial void OnSearchChanged(string value) => Rebuild();
    partial void OnAssetFilterChanged(string value) => Rebuild();
    partial void OnWalletFilterChanged(string value) => Rebuild();
    partial void OnKindFilterChanged(string value) => Rebuild();

    public override void Rebuild()
    {
        var cur = Currency;
        AssetFilters = [AllAssets, .. Service.Assets.Select(a => a.Symbol).Distinct().Order()];
        WalletFilters = [AllWallets, .. Service.Wallets.Select(w => w.Name)];
        if (!AssetFilters.Contains(AssetFilter)) AssetFilter = AllAssets;
        if (!WalletFilters.Contains(WalletFilter)) WalletFilter = AllWallets;

        var q = Search.Trim();
        var list = Service.Transactions.Where(t =>
            (AssetFilter == AllAssets || t.AssetIn?.Symbol == AssetFilter || t.AssetOut?.Symbol == AssetFilter) &&
            (WalletFilter == AllWallets || t.Wallet?.Name == WalletFilter || t.ToWallet?.Name == WalletFilter) &&
            (KindFilter == AllKinds || TxKindInfo.Label(t.Kind) == KindFilter));

        var rows = list.Select(t => ToRow(t, cur)).Where(r => q.Length == 0
            || r.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.Note.Contains(q, StringComparison.OrdinalIgnoreCase)
            || r.Wallet.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        Rows = rows;

        var buys = rows.Where(r => r.Tx.Kind == TxKind.Buy).Sum(r => r.Tx.ValueUsd + r.Tx.FeeUsd);
        var sells = rows.Where(r => r.Tx.Kind == TxKind.Sell).Sum(r => r.Tx.ValueUsd - r.Tx.FeeUsd);
        Summary = Loc.F("{0} opération(s) · Achats {1} · Ventes {2}", rows.Count, cur.Money(buys), cur.Money(sells));
        Warnings = Service.Result.Warnings;
    }

    private static TxRow ToRow(Transaction t, DisplayCurrency cur)
    {
        string In() => $"{Fmt.Qty(t.QtyIn)} {t.AssetIn?.Symbol}";
        string Out() => $"{Fmt.Qty(t.QtyOut)} {t.AssetOut?.Symbol}";
        var desc = t.Kind switch
        {
            TxKind.Buy or TxKind.Reward or TxKind.Staking => In(),
            TxKind.Sell => Out(),
            TxKind.Swap => $"{Out()}  →  {In()}",
            TxKind.Transfer => t.QtyIn > 0 && t.QtyIn != t.QtyOut ? Loc.F("{0} (reçu {1})", Out(), Fmt.Qty(t.QtyIn)) : Out(),
            _ => "",
        };
        var qty = t.Kind switch { TxKind.Sell => t.QtyOut, TxKind.Transfer => 0, _ => t.QtyIn };
        var sym = t.Kind == TxKind.Sell ? t.AssetOut?.Symbol : t.AssetIn?.Symbol;
        return new TxRow
        {
            Tx = t,
            Description = desc,
            Wallet = t.Kind == TxKind.Transfer ? $"{t.Wallet?.Name} → {t.ToWallet?.Name}" : t.Wallet?.Name ?? "",
            ValueText = t.Kind == TxKind.Transfer || (t.Kind == TxKind.Staking && t.ValueUsd == 0) ? "" : cur.Money(t.ValueUsd),
            UnitPriceText = qty > 0 && t.ValueUsd > 0 ? $"{cur.Price(t.ValueUsd / qty)} / {sym}" : "",
            FeeText = t.FeeUsd > 0 ? cur.Money(t.FeeUsd) : "",
        };
    }

    [RelayCommand]
    private async Task AddAsync(string? kind)
    {
        var tx = new Transaction { Kind = Enum.TryParse<TxKind>(kind, out var k) ? k : TxKind.Buy, Date = DateTime.Today };
        await OpenEditorAsync(tx, isNew: true);
    }

    [RelayCommand]
    private async Task EditAsync(TxRow? row)
    {
        row ??= Selected;
        if (row is null) return;
        await OpenEditorAsync(row.Tx, isNew: false);
    }

    [RelayCommand]
    private async Task DuplicateAsync(TxRow? row)
    {
        row ??= Selected;
        if (row is null) return;
        var t = row.Tx;
        var copy = new Transaction
        {
            Kind = t.Kind, Date = DateTime.Today, WalletId = t.WalletId, ToWalletId = t.ToWalletId,
            AssetInId = t.AssetInId, QtyIn = t.QtyIn, AssetOutId = t.AssetOutId, QtyOut = t.QtyOut,
            ValueUsd = t.ValueUsd, FeeUsd = t.FeeUsd, Note = t.Note,
        };
        await OpenEditorAsync(copy, isNew: true);
    }

    [RelayCommand]
    private async Task DeleteAsync(TxRow? row)
    {
        row ??= Selected;
        if (row is null) return;
        if (!await Dialogs.ConfirmAsync(Loc.T("Supprimer l'opération"),
                Loc.F("{0} du {1} : {2}\n\nCette suppression est définitive.", row.Kind, row.DateText, row.Description), Loc.T("Supprimer"), danger: true))
            return;
        await Service.DeleteTransactionAsync(row.Tx.Id);
    }

    private async Task OpenEditorAsync(Transaction tx, bool isNew)
    {
        if (Service.Wallets.Count == 0)
        {
            await Dialogs.InfoAsync(Loc.T("Aucun wallet"), Loc.T("Créez d'abord au moins un wallet ou exchange dans l'onglet Paramètres (ou importez votre fichier Excel)."));
            return;
        }
        var vm = new TransactionEditorViewModel(Service, Currency, tx, isNew);
        var dlg = new TransactionDialog { DataContext = vm, Owner = System.Windows.Application.Current.MainWindow };
        vm.CloseRequested += ok => dlg.DialogResult = ok;
        dlg.ShowDialog();
    }
}
