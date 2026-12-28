using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.App.Services;
using CryptoFolio.App.Views;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;

namespace CryptoFolio.App.ViewModels;

public sealed record KindOption(TxKind Kind, string Label, string Help);

public sealed partial class TransactionEditorViewModel : ObservableObject
{
    private readonly PortfolioService _service;
    private readonly int _id;
    private readonly decimal? _rate;
    private readonly bool _fromExcel;

    public TransactionEditorViewModel(PortfolioService service, DisplayCurrency currency, Transaction tx, bool isNew)
    {
        _service = service;
        Currency = currency;
        _id = isNew ? 0 : tx.Id;
        Title = isNew ? Loc.T("Nouvelle opération") : Loc.T("Modifier l'opération");

        Assets = new ObservableCollection<Asset>(service.Assets);
        Wallets = service.Wallets;
        _kind = Kinds.First(k => k.Kind == tx.Kind);
        _date = tx.Date;
        _wallet = Wallets.FirstOrDefault(w => w.Id == tx.WalletId) ?? (isNew ? LastWallet(service) : null);
        _toWallet = Wallets.FirstOrDefault(w => w.Id == tx.ToWalletId);
        _assetIn = Assets.FirstOrDefault(a => a.Id == tx.AssetInId);
        _assetOut = Assets.FirstOrDefault(a => a.Id == tx.AssetOutId);
        _qtyIn = tx.QtyIn > 0 ? Fmt.Qty(tx.QtyIn) : "";
        _qtyOut = tx.QtyOut > 0 ? Fmt.Qty(tx.QtyOut) : "";
        // Taux EUR/USD de l'opération : celui enregistré à sa saisie, sinon le cours actuel.
        // Un achat saisi en euros retrouve ainsi exactement son montant en euros.
        _rate = tx.EurUsdRate is > 0 ? tx.EurUsdRate : currency.EurUsd;
        // Un achat importé d'Excel est déjà compris dans le montant de départ en euros : il reste hors du calcul.
        _fromExcel = !isNew && tx.EurUsdRate is null && tx.Note?.StartsWith(Core.Import.ExcelImporter.ImportNote) == true;
        _amountInEur = _rate is > 0 && (currency.IsEur || (!isNew && tx.EurUsdRate is > 0));
        _value = tx.ValueUsd > 0 ? Fmt.Number(ToEntry(tx.ValueUsd), 2) : "";
        _fee = tx.FeeUsd > 0 ? Fmt.Number(ToEntry(tx.FeeUsd), 2) : "";
        _note = tx.Note ?? "";
        UpdateHints();
    }

    public event Action<bool>? CloseRequested;

    public DisplayCurrency Currency { get; }
    public string Title { get; }
    public ObservableCollection<Asset> Assets { get; }
    public IReadOnlyList<Wallet> Wallets { get; }

    public IReadOnlyList<KindOption> Kinds { get; } =
    [
        new(TxKind.Buy, Loc.T("Achat"), Loc.T("Vous avez acheté une crypto avec des euros ou des dollars.")),
        new(TxKind.Sell, Loc.T("Vente"), Loc.T("Vous avez vendu une crypto contre des euros ou des dollars.")),
        new(TxKind.Swap, "Swap", Loc.T("Vous avez échangé une crypto contre une autre. La plus/moins-value de la crypto cédée est calculée.")),
        new(TxKind.Transfer, Loc.T("Transfert"), Loc.T("Vous avez déplacé une crypto d'un wallet/exchange à un autre. Les frais de réseau payés en crypto réduisent la quantité reçue.")),
        new(TxKind.Staking, "Staking", Loc.T("Intérêts de staking reçus : ils s'ajoutent sans coût, donc votre prix moyen d'achat baisse. La valeur à la réception est facultative (pour information).")),
        new(TxKind.Reward, Loc.T("Récompense"), Loc.T("Airdrop, cashback… Indiquez la valeur au moment de la réception : elle devient son coût de revient.")),
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowIn), nameof(ShowOut), nameof(ShowValue), nameof(ShowFee), nameof(ShowToWallet),
        nameof(InLabel), nameof(OutLabel), nameof(ValueLabel), nameof(WalletLabel), nameof(QtyInLabel))]
    private KindOption _kind;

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
    [ObservableProperty] private bool _amountInEur;
    [ObservableProperty] private string _unitPriceHint = "";
    [ObservableProperty] private string _availableHint = "";
    [ObservableProperty] private string _eurHint = "";
    [ObservableProperty] private string _error = "";
    [ObservableProperty] private bool _isBusy;

    public bool CanUseEur => _rate is > 0;
    public string AmountSymbol => AmountInEur ? "€" : "$";

    public bool ShowIn => Kind.Kind is TxKind.Buy or TxKind.Swap or TxKind.Reward or TxKind.Staking;
    public bool ShowOut => Kind.Kind is TxKind.Sell or TxKind.Swap or TxKind.Transfer;
    public bool ShowValue => Kind.Kind != TxKind.Transfer;
    public bool ShowFee => Kind.Kind is TxKind.Buy or TxKind.Sell or TxKind.Swap;
    public bool ShowToWallet => Kind.Kind == TxKind.Transfer;

    public string InLabel => Kind.Kind switch { TxKind.Buy => Loc.T("Crypto achetée"), TxKind.Swap => Loc.T("Crypto reçue"), _ => Loc.T("Crypto reçue") };
    public string QtyInLabel => Kind.Kind == TxKind.Transfer ? Loc.T("Quantité reçue (si frais)") : Loc.T("Quantité");
    public string OutLabel => Kind.Kind switch { TxKind.Sell => Loc.T("Crypto vendue"), TxKind.Swap => Loc.T("Crypto cédée"), _ => Loc.T("Crypto transférée") };
    public string ValueLabel => Kind.Kind switch
    {
        TxKind.Buy => Loc.T("Montant payé (hors frais)"),
        TxKind.Sell => Loc.T("Montant reçu (avant frais)"),
        TxKind.Swap => Loc.T("Valeur de l'échange"),
        TxKind.Staking => Loc.T("Valeur à la réception (facultatif)"),
        _ => Loc.T("Valeur à la réception"),
    };
    public string WalletLabel => Kind.Kind == TxKind.Transfer ? Loc.T("Depuis") : Loc.T("Wallet / exchange");

    partial void OnKindChanged(KindOption value) => UpdateHints();
    partial void OnAssetInChanged(Asset? value) => UpdateHints();
    partial void OnAssetOutChanged(Asset? value) => UpdateHints();
    partial void OnQtyInChanged(string value) => UpdateHints();
    partial void OnQtyOutChanged(string value) => UpdateHints();
    partial void OnValueChanged(string value) => UpdateHints();
    partial void OnWalletChanged(Wallet? value) => UpdateHints();

    partial void OnAmountInEurChanged(bool value)
    {
        // Convertit les montants déjà saisis dans la nouvelle devise.
        if (_rate is not > 0) return;
        var rate = _rate.Value;
        if (Fmt.TryParseDecimal(Value, out var v)) Value = Fmt.Number(value ? v / rate : v * rate, 2);
        if (Fmt.TryParseDecimal(Fee, out var f)) Fee = Fmt.Number(value ? f / rate : f * rate, 2);
        OnPropertyChanged(nameof(AmountSymbol));
        UpdateHints();
    }

    private decimal ToEntry(decimal usd) => AmountInEur && _rate is > 0 ? usd / _rate.Value : usd;
    private decimal FromEntry(decimal amount) => AmountInEur && _rate is > 0 ? amount * _rate.Value : amount;

    partial void OnFeeChanged(string value) => UpdateHints();

    private static Wallet? LastWallet(PortfolioService s) =>
        s.Transactions.FirstOrDefault()?.Wallet is { } w ? s.Wallets.FirstOrDefault(x => x.Id == w.Id) : s.Wallets.FirstOrDefault();

    private void UpdateHints()
    {
        // Prix unitaire implicite
        var qty = Kind.Kind == TxKind.Sell ? QtyOut : QtyIn;
        var sym = Kind.Kind == TxKind.Sell ? AssetOut?.Symbol : AssetIn?.Symbol;
        UnitPriceHint = ShowValue && Fmt.TryParseDecimal(Value, out var v) && Fmt.TryParseDecimal(qty, out var q) && q > 0 && v > 0
            ? Loc.F("Soit {0} {1} par {2}", Fmt.Price(v / q), AmountSymbol, sym)
            : "";

        // Part de l'achat comptée dans le « Total investi (€) »
        if (Kind.Kind == TxKind.Buy)
        {
            if (_fromExcel)
                EurHint = Loc.T("Achat importé d'Excel : il est déjà compris dans le montant de départ du total investi (€).");
            else if (_rate is not > 0)
                EurHint = Loc.T("Taux EUR/USD inconnu : mettez à jour les cours pour que cet achat compte dans le total investi en euros.");
            else if (Fmt.TryParseDecimal(Value, out var amount) && amount > 0)
            {
                var fee = Fmt.TryParseDecimal(Fee, out var f) ? f : 0;
                var eur = AmountInEur ? amount + fee : (amount + fee) / _rate.Value;
                EurHint = Loc.F("Ajouté au total investi : {0} €", Fmt.Number(eur, 2)) +
                          (AmountInEur ? "" : Loc.F(" (1 € = {0} $). Basculez sur € pour saisir le montant exact débité.", Fmt.Number(_rate.Value, 4)));
            }
            else EurHint = "";
        }
        else EurHint = "";

        // Quantité disponible pour une sortie
        if (ShowOut && AssetOut is not null)
        {
            var pos = _service.Result.Positions.FirstOrDefault(p => p.Asset.Id == AssetOut.Id);
            var inWallet = Wallet is not null && pos is not null ? pos.UnitsByWallet.GetValueOrDefault(Wallet.Id) : 0;
            AvailableHint = pos is null ? Loc.F("Aucun {0} détenu actuellement.", AssetOut.Symbol)
                : Loc.F("Détenu : {0} {1} au total", Fmt.Qty(pos.Units), AssetOut.Symbol) + (Wallet is not null ? Loc.F(", {0} sur {1}", Fmt.Qty(inWallet), Wallet.Name) : "");
        }
        else AvailableHint = "";
    }

    [RelayCommand]
    private void SelectKind(KindOption option) => Kind = option;

    [RelayCommand]
    private void UseMarketPrice()
    {
        // Valeur = quantité × cours actuel (pratique pour un swap ou une récompense récente).
        var (asset, qty) = Kind.Kind == TxKind.Sell || (Kind.Kind == TxKind.Swap && AssetOut?.PriceUsd is > 0 && Fmt.TryParseDecimal(QtyOut, out _))
            ? (AssetOut, QtyOut) : (AssetIn, QtyIn);
        if (asset?.PriceUsd is not > 0 || !Fmt.TryParseDecimal(qty, out var q) || q <= 0)
        {
            Error = Loc.T("Choisissez la crypto et la quantité, et vérifiez que son cours est disponible.");
            return;
        }
        Error = "";
        Value = Fmt.Number(ToEntry(q * asset.PriceUsd!.Value), 2);
    }

    [RelayCommand]
    private void UseAllAvailable()
    {
        if (AssetOut is null) return;
        var pos = _service.Result.Positions.FirstOrDefault(p => p.Asset.Id == AssetOut.Id);
        if (pos is null) return;
        var units = Wallet is not null && pos.UnitsByWallet.TryGetValue(Wallet.Id, out var u) ? u : pos.Units;
        QtyOut = Fmt.Qty(units);
    }

    [RelayCommand]
    private async Task NewAssetAsync(string? target)
    {
        var vm = new AssetSearchViewModel(_service);
        var dlg = new AssetSearchDialog { DataContext = vm, Owner = System.Windows.Application.Current.Windows.OfType<TransactionDialog>().FirstOrDefault() };
        vm.CloseRequested += ok => dlg.DialogResult = ok;
        if (dlg.ShowDialog() != true || vm.Result is null) return;
        var asset = vm.Result;
        var existing = Assets.FirstOrDefault(a => a.Id == asset.Id);
        if (existing is null)
        {
            // Insère par ordre alphabétique
            var idx = Assets.TakeWhile(a => string.Compare(a.Symbol, asset.Symbol, StringComparison.OrdinalIgnoreCase) < 0).Count();
            Assets.Insert(idx, asset);
            existing = asset;
        }
        if (target == "out") AssetOut = existing; else AssetIn = existing;
        await Task.CompletedTask;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        Error = "";
        try
        {
            decimal Parse(string s, string what, bool required)
            {
                what = Loc.T(what);
                if (string.IsNullOrWhiteSpace(s))
                {
                    if (required) throw new ArgumentException(Loc.F("Indiquez {0}.", what));
                    return 0;
                }
                if (!Fmt.TryParseDecimal(s, out var d)) throw new ArgumentException(Loc.F("{0} n'est pas un nombre valide : « {1} ».", $"{char.ToUpper(what[0])}{what[1..]}", s));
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
                QtyIn = ShowIn ? Parse(QtyIn, "la quantité reçue", true) : k == TxKind.Transfer ? Parse(QtyIn, "la quantité reçue", false) : 0,
                AssetOutId = ShowOut ? AssetOut?.Id : null,
                QtyOut = ShowOut ? Parse(QtyOut, "la quantité cédée", true) : 0,
                ValueUsd = ShowValue ? FromEntry(Parse(Value, "le montant", k is TxKind.Buy or TxKind.Swap)) : 0,
                FeeUsd = ShowFee ? FromEntry(Parse(Fee, "les frais", false)) : 0,
                EurUsdRate = _fromExcel ? null : _rate,
                Note = Note,
            };
            if (k == TxKind.Sell && tx.ValueUsd <= 0) throw new ArgumentException(Loc.T("Indiquez le montant reçu."));
            if (Date.Date > DateTime.Today) throw new ArgumentException(Loc.T("La date ne peut pas être dans le futur."));

            IsBusy = true;
            await _service.SaveTransactionAsync(tx);
            CloseRequested?.Invoke(true);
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
    private void Cancel() => CloseRequested?.Invoke(false);
}
