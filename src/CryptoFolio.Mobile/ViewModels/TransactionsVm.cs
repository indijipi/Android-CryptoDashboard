using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile.ViewModels;

public static class Kinds
{
    public static string Label(TxKind k) => Loc.T(k switch
    {
        TxKind.Buy => "Achat", TxKind.Sell => "Vente", TxKind.Swap => "Swap",
        TxKind.Transfer => "Transfert", TxKind.Reward => "Récompense", TxKind.Staking => "Staking", _ => k.ToString(),
    });

    public static Color Color(TxKind k) => k switch
    {
        TxKind.Buy => Ui.Positive,
        TxKind.Sell => Ui.Negative,
        TxKind.Swap => Ui.Accent,
        TxKind.Transfer => Ui.Dim,
        TxKind.Reward => Ui.Warning,
        TxKind.Staking => Ui.StakingColor,
        _ => Ui.Neutral,
    };
}

public sealed class TxItem
{
    public required Transaction Tx { get; init; }
    public string Date => Tx.Date.ToString(Loc.T("dd/MM/yyyy"), Fmt.Culture);
    public string Kind => Kinds.Label(Tx.Kind);
    public Color KindColor => Kinds.Color(Tx.Kind);
    public string Description { get; init; } = "";
    public string Wallet { get; init; } = "";
    public string Amount { get; init; } = "";
    public string Note => Tx.Note ?? "";
    public bool HasNote => !string.IsNullOrWhiteSpace(Tx.Note);
}

public sealed partial class TransactionsVm(AppState state) : PageVm(state)
{
    public static string AllKinds => Loc.T("Tous les types");

    [ObservableProperty] private IReadOnlyList<TxItem> _rows = [];
    [ObservableProperty] private string _search = "";
    [ObservableProperty] private string _kindFilter = AllKinds;
    [ObservableProperty] private string _summary = "";

    public IReadOnlyList<string> KindFilters { get; } = [AllKinds, .. Enum.GetValues<TxKind>().Select(Kinds.Label)];

    partial void OnSearchChanged(string value) => Rebuild();
    partial void OnKindFilterChanged(string value) => Rebuild();

    public override void Rebuild()
    {
        var q = Search.Trim();
        Rows = Service.Transactions
            .Where(t => KindFilter == AllKinds || Kinds.Label(t.Kind) == KindFilter)
            .Select(ToItem)
            .Where(i => q.Length == 0 || i.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || i.Wallet.Contains(q, StringComparison.OrdinalIgnoreCase) || i.Note.Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToList();
        Summary = Loc.F("{0} opération(s)", Rows.Count);
    }

    private TxItem ToItem(Transaction t)
    {
        string In() => $"{Fmt.Qty(t.QtyIn)} {t.AssetIn?.Symbol}";
        string Out() => $"{Fmt.Qty(t.QtyOut)} {t.AssetOut?.Symbol}";
        return new TxItem
        {
            Tx = t,
            Description = t.Kind switch
            {
                TxKind.Buy or TxKind.Reward or TxKind.Staking => In(),
                TxKind.Sell => Out(),
                TxKind.Swap => $"{Out()} → {In()}",
                TxKind.Transfer => Out(),
                _ => "",
            },
            Wallet = t.Kind == TxKind.Transfer ? $"{t.Wallet?.Name} → {t.ToWallet?.Name}" : t.Wallet?.Name ?? "",
            Amount = t.Kind == TxKind.Transfer || t.ValueUsd == 0 ? "" : Cur.Money(t.ValueUsd),
        };
    }

    [RelayCommand]
    private async Task AddAsync(string? kind)
    {
        var k = Enum.TryParse<TxKind>(kind, out var parsed) ? parsed : TxKind.Buy;
        await OpenEditorAsync(new Transaction { Kind = k, Date = DateTime.Today }, isNew: true);
    }

    [RelayCommand]
    private async Task NewAsync()
    {
        var choice = await Ui.Top.DisplayActionSheetAsync(Loc.T("Nouvelle opération"), Loc.T("Annuler"), null,
            new[] { TxKind.Buy, TxKind.Sell, TxKind.Swap, TxKind.Transfer, TxKind.Staking, TxKind.Reward }.Select(Kinds.Label).ToArray());
        var kind = Enum.GetValues<TxKind>().FirstOrDefault(k => Kinds.Label(k) == choice, (TxKind)(-1));
        if ((int)kind < 0) return;
        await OpenEditorAsync(new Transaction { Kind = kind, Date = DateTime.Today }, isNew: true);
    }

    [RelayCommand]
    private async Task EditAsync(TxItem? item)
    {
        if (item is null) return;
        await OpenEditorAsync(item.Tx, isNew: false);
    }

    [RelayCommand]
    private async Task DuplicateAsync(TxItem? item)
    {
        if (item is null) return;
        var t = item.Tx;
        await OpenEditorAsync(new Transaction
        {
            Kind = t.Kind, Date = DateTime.Today, WalletId = t.WalletId, ToWalletId = t.ToWalletId, AssetInId = t.AssetInId, QtyIn = t.QtyIn,
            AssetOutId = t.AssetOutId, QtyOut = t.QtyOut, ValueUsd = t.ValueUsd, FeeUsd = t.FeeUsd, Note = t.Note,
        }, isNew: true);
    }

    [RelayCommand]
    private async Task DeleteAsync(TxItem? item)
    {
        if (item is null) return;
        if (!await Ui.Confirm(Loc.T("Supprimer l'opération"), Loc.F("{0} du {1} : {2}\n\nCette suppression est définitive.", item.Kind, item.Date, item.Description), Loc.T("Supprimer")))
            return;
        await Service.DeleteTransactionAsync(item.Tx.Id);
    }

    public async Task OpenEditorAsync(Transaction tx, bool isNew)
    {
        if (Service.Wallets.Count == 0)
        {
            await Ui.Alert(Loc.T("Aucun wallet"), Loc.T("Créez d'abord un wallet ou exchange dans Paramètres (ou restaurez une sauvegarde de votre PC)."));
            return;
        }
        var vm = new EditorVm(State, tx, isNew);
        await Ui.Nav.PushModalAsync(new TransactionEditorPage(vm));
    }
}
