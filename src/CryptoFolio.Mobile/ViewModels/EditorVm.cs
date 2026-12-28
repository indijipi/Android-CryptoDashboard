using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile.ViewModels;

public sealed partial class KindChip(TxKind kind, string label, string help) : ObservableObject
{
    public TxKind Kind { get; } = kind;
    public string Label { get; } = label;
    public string Help { get; } = help;
    [ObservableProperty] private bool _isSelected;
}

/// <summary>Saisie / modification d'une opération (même logique que la version Windows).</summary>
public sealed partial class EditorVm : ObservableObject
{
    private readonly AppState _state;
    private readonly int _id;
    private readonly decimal? _rate;
    private readonly bool _fromExcel;

    public EditorVm(AppState state, Transaction tx, bool isNew)
    {
        _state = state;
        var s = state.Service;
        _id = isNew ? 0 : tx.Id;
        Title = isNew ? Loc.T("Nouvelle opération") : Loc.T("Modifier l'opération");
        Assets = new ObservableCollection<Asset>(Choices(tx.AssetInId, tx.AssetOutId));
        Wallets = s.Wallets;
        foreach (var c in Chips) c.IsSelected = c.Kind == tx.Kind;
        _kind = Chips.First(c => c.Kind == tx.Kind);
        _date = tx.Date;
        _wallet = Wallets.FirstOrDefault(w => w.Id == tx.WalletId)
                  ?? (isNew ? (s.Transactions.FirstOrDefault()?.Wallet is { } lw ? Wallets.FirstOrDefault(w => w.Id == lw.Id) : null) ?? Wallets.FirstOrDefault() : null);
        _toWallet = Wallets.FirstOrDefault(w => w.Id == tx.ToWalletId);
        _assetIn = Assets.FirstOrDefault(a => a.Id == tx.AssetInId);
        _assetOut = Assets.FirstOrDefault(a => a.Id == tx.AssetOutId);
        _qtyIn = tx.QtyIn > 0 ? Fmt.Qty(tx.QtyIn) : "";
        _qtyOut = tx.QtyOut > 0 ? Fmt.Qty(tx.QtyOut) : "";
        _rate = tx.EurUsdRate is > 0 ? tx.EurUsdRate : state.Currency.EurUsd;
        _fromExcel = !isNew && tx.EurUsdRate is null && tx.Note?.StartsWith(PortfolioService.ExcelImportNote) == true;
        _amountInEur = _rate is > 0 && (state.Currency.IsEur || (!isNew && tx.EurUsdRate is > 0));
        _value = tx.ValueUsd > 0 ? Fmt.Number(ToEntry(tx.ValueUsd), 2) : "";
        _fee = tx.FeeUsd > 0 ? Fmt.Number(ToEntry(tx.FeeUsd), 2) : "";
        _note = tx.Note ?? "";
        Hints();
    }

    /// <summary>Cryptos proposées : toutes sauf celles masquées par l'utilisateur, mais toujours celles de l'opération en cours.</summary>
    private IEnumerable<Asset> Choices(int? inId, int? outId) =>
        _state.Service.Assets.Where(a => !_state.Service.HiddenAssetIds.Contains(a.Id) || a.Id == inId || a.Id == outId);

    public event Action? Closed;

    public string Title { get; }
    /// <summary>Opération existante : le bouton « Supprimer » est proposé.</summary>
    public bool CanDelete => _id != 0;
    public ObservableCollection<Asset> Assets { get; }
    public IReadOnlyList<Wallet> Wallets { get; }

    public IReadOnlyList<KindChip> Chips { get; } =
    [
        new(TxKind.Buy, Loc.T("Achat"), Loc.T("Achat d'une crypto avec des euros ou des dollars.")),
        new(TxKind.Sell, Loc.T("Vente"), Loc.T("Vente d'une crypto contre des euros ou des dollars.")),
        new(TxKind.Swap, Loc.T("Swap"), Loc.T("Échange d'une crypto contre une autre : la plus/moins-value de la crypto cédée est calculée.")),
        new(TxKind.Transfer, Loc.T("Transfert"), Loc.T("Déplacement d'une crypto d'un wallet à un autre.")),
        new(TxKind.Staking, Loc.T("Staking"), Loc.T("Intérêts de staking : ajoutés sans coût, ils font baisser le prix moyen.")),
        new(TxKind.Reward, Loc.T("Récompense"), Loc.T("Airdrop, cashback… comptés à leur valeur à la réception.")),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowIn), nameof(ShowOut), nameof(ShowValue), nameof(ShowFee), nameof(ShowToWallet), nameof(InLabel), nameof(OutLabel), nameof(ValueLabel), nameof(WalletLabel))]
    private KindChip _kind;

    [ObservableProperty] private DateTime _date;
    [ObservableProperty] private Wallet? _wallet;
    [ObservableProperty] private Wallet? _toWallet;
    [ObservableProperty] private Asset? _assetIn;
    [ObservableProperty] private Asset? _assetOut;
    [ObservableProperty] private string _qtyIn;
    [ObservableProperty] private string _qtyOut;
    [ObservableProperty] private string _value;
    [ObservableProperty] private string _fee;
    [ObservableProperty] private string _note;
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(AmountSymbol))] private bool _amountInEur;
    [ObservableProperty] private string _unitHint = "";
    [ObservableProperty] private string _eurHint = "";
    [ObservableProperty] private string _availableHint = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _isBusy;

    public bool CanUseEur => _rate is > 0;
    public string AmountSymbol => AmountInEur ? "€" : "$";
    public bool ShowIn => Kind.Kind is TxKind.Buy or TxKind.Swap or TxKind.Reward or TxKind.Staking;
    public bool ShowOut => Kind.Kind is TxKind.Sell or TxKind.Swap or TxKind.Transfer;
    public bool ShowValue => Kind.Kind != TxKind.Transfer;
    public bool ShowFee => Kind.Kind is TxKind.Buy or TxKind.Sell or TxKind.Swap;
    public bool ShowToWallet => Kind.Kind == TxKind.Transfer;
    public string InLabel => Loc.T(Kind.Kind == TxKind.Buy ? "Crypto achetée" : "Crypto reçue");
    public string OutLabel => Loc.T(Kind.Kind switch { TxKind.Sell => "Crypto vendue", TxKind.Swap => "Crypto cédée", _ => "Crypto transférée" });
    public string ValueLabel => Loc.T(Kind.Kind switch
    {
        TxKind.Buy => "Montant payé (hors frais)",
        TxKind.Sell => "Montant reçu (avant frais)",
        TxKind.Swap => "Valeur de l'échange",
        TxKind.Staking => "Valeur à la réception (facultatif)",
        _ => "Valeur à la réception",
    });
    public string WalletLabel => Loc.T(Kind.Kind == TxKind.Transfer ? "Depuis" : "Wallet / exchange");

    partial void OnKindChanged(KindChip value)
    {
        foreach (var c in Chips) c.IsSelected = c == value;
        Hints();
    }
    partial void OnAssetInChanged(Asset? value) => Hints();
    partial void OnAssetOutChanged(Asset? value) => Hints();
    partial void OnQtyInChanged(string value) => Hints();
    partial void OnQtyOutChanged(string value) => Hints();
    partial void OnValueChanged(string value) => Hints();
    partial void OnFeeChanged(string value) => Hints();
    partial void OnWalletChanged(Wallet? value) => Hints();

    partial void OnAmountInEurChanged(bool value)
    {
        if (_rate is not > 0) return;
        var rate = _rate.Value;
        if (Fmt.TryParseDecimal(Value, out var v)) Value = Fmt.Number(value ? v / rate : v * rate, 2);
        if (Fmt.TryParseDecimal(Fee, out var f)) Fee = Fmt.Number(value ? f / rate : f * rate, 2);
        Hints();
    }

    private decimal ToEntry(decimal usd) => AmountInEur && _rate is > 0 ? usd / _rate.Value : usd;
    private decimal FromEntry(decimal amount) => AmountInEur && _rate is > 0 ? amount * _rate.Value : amount;

    private void Hints()
    {
        var qty = Kind.Kind == TxKind.Sell ? QtyOut : QtyIn;
        var sym = Kind.Kind == TxKind.Sell ? AssetOut?.Symbol : AssetIn?.Symbol;
        UnitHint = ShowValue && Fmt.TryParseDecimal(Value, out var v) && Fmt.TryParseDecimal(qty, out var q) && q > 0 && v > 0
            ? Loc.F("Soit {0} {1} par {2}", Fmt.Price(v / q), AmountSymbol, sym) : "";

        EurHint = "";
        if (Kind.Kind == TxKind.Buy)
        {
            if (_fromExcel) EurHint = Loc.T("Achat importé d'Excel : déjà compris dans le montant de départ du total investi (€).");
            else if (_rate is not > 0) EurHint = Loc.T("Taux EUR/USD inconnu : mettez à jour les cours pour compter cet achat dans le total investi (€).");
            else if (Fmt.TryParseDecimal(Value, out var a) && a > 0)
            {
                var fee = Fmt.TryParseDecimal(Fee, out var f) ? f : 0;
                EurHint = Loc.F("Ajouté au total investi : {0} €", Fmt.Number(AmountInEur ? a + fee : (a + fee) / _rate.Value, 2));
            }
        }

        AvailableHint = "";
        if (ShowOut && AssetOut is not null)
        {
            var pos = _state.Service.Result.Positions.FirstOrDefault(p => p.Asset.Id == AssetOut.Id);
            var inWallet = Wallet is not null && pos is not null ? pos.UnitsByWallet.GetValueOrDefault(Wallet.Id) : 0;
            AvailableHint = pos is null ? Loc.F("Aucun {0} détenu.", AssetOut.Symbol)
                : Loc.F("Détenu : {0} au total", Fmt.Qty(pos.Units)) + (Wallet is not null ? Loc.F(", {0} sur {1}", Fmt.Qty(inWallet), Wallet.Name) : "");
        }
    }

    [RelayCommand]
    private void SelectKind(KindChip chip) => Kind = chip;

    [RelayCommand]
    private void UseMarketPrice()
    {
        var (asset, qty) = Kind.Kind == TxKind.Sell || (Kind.Kind == TxKind.Swap && AssetOut?.PriceUsd is > 0 && Fmt.TryParseDecimal(QtyOut, out _))
            ? (AssetOut, QtyOut) : (AssetIn, QtyIn);
        if (asset?.PriceUsd is not > 0 || !Fmt.TryParseDecimal(qty, out var q) || q <= 0)
        {
            Error = Loc.T("Choisissez la crypto et la quantité (cours requis).");
            return;
        }
        Error = "";
        Value = Fmt.Number(ToEntry(q * asset.PriceUsd!.Value), 2);
    }

    [RelayCommand]
    private void UseAll()
    {
        if (AssetOut is null) return;
        var pos = _state.Service.Result.Positions.FirstOrDefault(p => p.Asset.Id == AssetOut.Id);
        if (pos is null) return;
        QtyOut = Fmt.Qty(Wallet is not null && pos.UnitsByWallet.TryGetValue(Wallet.Id, out var u) ? u : pos.Units);
    }

    [RelayCommand]
    private async Task NewAssetAsync(string? target)
    {
        var vm = new AssetSearchVm(_state.Service);
        var page = new AssetSearchPage(vm);
        await Ui.Nav.PushModalAsync(page);
        var asset = await vm.Completion.Task;
        if (asset is null) return;
        var existing = Assets.FirstOrDefault(a => a.Id == asset.Id);
        if (existing is null)
        {
            var idx = Assets.TakeWhile(a => string.Compare(a.Symbol, asset.Symbol, StringComparison.OrdinalIgnoreCase) < 0).Count();
            Assets.Insert(idx, asset);
            existing = asset;
        }
        if (target == "out") AssetOut = existing; else AssetIn = existing;
    }

    /// <summary>Ouvre la liste des cryptos (ajouter, masquer, supprimer), puis met à jour les choix sans perdre la sélection.</summary>
    [RelayCommand]
    private async Task EditAssetsAsync()
    {
        var vm = new AssetListVm(_state.Service);
        await Ui.Nav.PushModalAsync(new AssetListPage(vm));
        await vm.Completion.Task;
        int? inId = AssetIn?.Id, outId = AssetOut?.Id;
        var list = Choices(inId, outId).ToList();
        Assets.Clear();
        foreach (var a in list) Assets.Add(a);
        AssetIn = list.FirstOrDefault(a => a.Id == inId);
        AssetOut = list.FirstOrDefault(a => a.Id == outId);
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        Error = "";
        try
        {
            decimal Parse(string s, string what, bool required)
            {
                if (string.IsNullOrWhiteSpace(s))
                {
                    if (required) throw new ArgumentException(Loc.F("Indiquez {0}.", Loc.T(what)));
                    return 0;
                }
                if (!Fmt.TryParseDecimal(s, out var d)) throw new ArgumentException(Loc.F("Nombre invalide pour {0} : « {1} ».", Loc.T(what), s));
                return d;
            }
            var k = Kind.Kind;
            var tx = new Transaction
            {
                Id = _id,
                Kind = k,
                Date = Date.Date,
                WalletId = Wallet?.Id ?? 0,
                ToWalletId = ToWallet?.Id,
                AssetInId = ShowIn ? AssetIn?.Id : null,
                QtyIn = ShowIn ? Parse(QtyIn, "la quantité", true) : k == TxKind.Transfer ? Parse(QtyIn, "la quantité reçue", false) : 0,
                AssetOutId = ShowOut ? AssetOut?.Id : null,
                QtyOut = ShowOut ? Parse(QtyOut, "la quantité cédée", true) : 0,
                ValueUsd = ShowValue ? FromEntry(Parse(Value, "le montant", k is TxKind.Buy or TxKind.Swap or TxKind.Sell)) : 0,
                FeeUsd = ShowFee ? FromEntry(Parse(Fee, "les frais", false)) : 0,
                EurUsdRate = _fromExcel ? null : _rate,
                Note = Note,
            };
            if (Date.Date > DateTime.Today) throw new ArgumentException(Loc.T("La date ne peut pas être dans le futur."));
            IsBusy = true;
            await _state.Service.SaveTransactionAsync(tx);
            await CloseAsync();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task DeleteAsync()
    {
        if (_id == 0) return;
        if (!await Ui.Confirm(Loc.T("Supprimer l'opération"), Loc.T("Cette opération sera supprimée définitivement et vos positions recalculées."), Loc.T("Supprimer")))
            return;
        try
        {
            IsBusy = true;
            await _state.Service.DeleteTransactionAsync(_id);
            await CloseAsync();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            Error = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        await Ui.Nav.PopModalAsync();
        Closed?.Invoke();
    }
}
