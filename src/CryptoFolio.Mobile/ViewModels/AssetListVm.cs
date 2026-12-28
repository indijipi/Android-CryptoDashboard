using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;
using CryptoFolio.Core.Portfolio;
using CryptoFolio.Mobile.Services;
using CryptoFolio.Mobile.Views;

namespace CryptoFolio.Mobile.ViewModels;

public sealed partial class AssetListItem(Asset asset, int transactions, bool visible, Func<AssetListItem, Task> onToggled) : ObservableObject
{
    public int Id => asset.Id;
    public string Symbol => asset.Symbol;
    public string Name => asset.Name;
    public string Usage { get; } = transactions == 0 ? Loc.T("Aucune opération") : Loc.F("{0} opération(s)", transactions);
    /// <summary>Une crypto utilisée par des opérations ne peut qu'être masquée.</summary>
    public bool CanDelete { get; } = transactions == 0;
    public string ToggleHint => Loc.F("Afficher {0} dans la liste", Symbol);
    public string DeleteHint => Loc.F("Supprimer {0}", Symbol);

    [ObservableProperty] private bool _isShown = visible;

    partial void OnIsShownChanged(bool value) => _ = onToggled(this);
}

/// <summary>Liste des cryptos proposées à la saisie d'une opération : ajouter, masquer, supprimer.</summary>
public sealed partial class AssetListVm : ObservableObject
{
    private readonly PortfolioService _service;

    public AssetListVm(PortfolioService service)
    {
        _service = service;
        Reload();
    }

    public TaskCompletionSource Completion { get; } = new();

    [ObservableProperty] private IReadOnlyList<AssetListItem> _items = [];

    private void Reload() => Items = _service.Assets
        .Select(a => new AssetListItem(a, _service.TransactionCountOf(a.Id), !_service.HiddenAssetIds.Contains(a.Id), ToggleAsync)).ToList();

    // Un enregistrement à la fois : deux interrupteurs touchés coup sur coup ne doivent pas s'écraser.
    private readonly SemaphoreSlim _gate = new(1, 1);

    private async Task ToggleAsync(AssetListItem item)
    {
        await _gate.WaitAsync();
        try { await _service.SetAssetHiddenAsync(item.Id, !item.IsShown); }
        catch (Exception ex) { await Ui.Alert(Loc.T("Liste des cryptos"), ex.Message); }
        finally { _gate.Release(); }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        var vm = new AssetSearchVm(_service);
        await Ui.Nav.PushModalAsync(new AssetSearchPage(vm));
        if (await vm.Completion.Task is not null) Reload();
    }

    [RelayCommand]
    private async Task DeleteAsync(AssetListItem? item)
    {
        if (item is null) return;
        var alerts = _service.PriceAlerts.Count(a => a.AssetId == item.Id);
        var tiers = _service.SellTargetsOf(item.Id).Count;
        var text = Loc.T("Cette crypto sera retirée de la liste.");
        if (alerts + tiers > 0) text += " " + Loc.F("Ses {0} alerte(s) et {1} palier(s) de vente seront aussi supprimés.", alerts, tiers);
        if (!await Ui.Confirm(item.DeleteHint, text, Loc.T("Supprimer"))) return;
        await _gate.WaitAsync();
        try
        {
            await _service.DeleteAssetAsync(item.Id);
            Reload();
        }
        catch (InvalidOperationException ex) { await Ui.Alert(item.DeleteHint, ex.Message); }
        finally { _gate.Release(); }
    }

    [RelayCommand]
    private async Task CloseAsync()
    {
        // Attend la fin d'un enregistrement en cours, pour que la liste de l'opération soit à jour.
        await _gate.WaitAsync();
        _gate.Release();
        await Ui.Nav.PopModalAsync();
        Completion.TrySetResult();
    }
}
