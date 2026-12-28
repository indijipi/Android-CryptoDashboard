using CryptoFolio.Core.Localization;
using CryptoFolio.Core.Models;

namespace CryptoFolio.Core.Portfolio;

/// <summary>Position calculée pour un actif, tous wallets confondus.</summary>
public sealed class Position
{
    public required Asset Asset { get; init; }
    public decimal Units { get; internal set; }

    /// <summary>Coût de revient des unités détenues (méthode du prix moyen pondéré).</summary>
    public decimal CostBasisUsd { get; internal set; }

    /// <summary>Plus/moins-values déjà encaissées par des ventes ou des swaps.</summary>
    public decimal RealizedPnlUsd { get; internal set; }

    /// <summary>Total payé en fiat sur cet actif (achats + frais), hors swaps.</summary>
    public decimal FiatInvestedUsd { get; internal set; }

    /// <summary>Unités reçues en intérêts de staking (cumul, même si une partie a été vendue depuis).</summary>
    public decimal StakingUnits { get; internal set; }

    /// <summary>Valeur des intérêts de staking au moment de leur réception (si elle a été saisie).</summary>
    public decimal StakingValueAtReceiptUsd { get; internal set; }

    /// <summary>Valeur actuelle des unités reçues en staking.</summary>
    public decimal StakingValueUsd => StakingUnits * PriceUsd;

    public Dictionary<int, decimal> UnitsByWallet { get; } = new();

    public decimal AvgPriceUsd => Units > 0 ? CostBasisUsd / Units : 0;
    public decimal PriceUsd => Asset.PriceUsd ?? 0;
    public decimal ValueUsd => Units * PriceUsd;
    public decimal UnrealizedPnlUsd => ValueUsd - CostBasisUsd;
    public double? UnrealizedPct => CostBasisUsd > 0 ? (double)(UnrealizedPnlUsd / CostBasisUsd) : null;
    public decimal? TargetValueUsd => Asset.TargetPriceUsd is { } t ? t * Units : null;
    public bool IsOpen => Units > PortfolioCalculator.Dust;
}

public sealed class PortfolioResult
{
    public required IReadOnlyList<Position> Positions { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }

    /// <summary>Fiat injecté (achats + frais) moins fiat récupéré (ventes − frais).</summary>
    public decimal NetFiatInvestedUsd { get; init; }

    public IEnumerable<Position> Open => Positions.Where(p => p.IsOpen);
    public decimal TotalValueUsd => Open.Sum(p => p.ValueUsd);
    public decimal TotalCostBasisUsd => Open.Sum(p => p.CostBasisUsd);
    public decimal TotalUnrealizedUsd => TotalValueUsd - TotalCostBasisUsd;
    public double? TotalUnrealizedPct => TotalCostBasisUsd > 0 ? (double)(TotalUnrealizedUsd / TotalCostBasisUsd) : null;
    public decimal TotalRealizedUsd => Positions.Sum(p => p.RealizedPnlUsd);
    public decimal TotalStakingValueUsd => Positions.Sum(p => p.StakingValueUsd);

    /// <summary>
    /// Valeur des cryptos détenues aujourd'hui aux cours d'il y a 24 h ou 7 jours, d'après la variation de chaque crypto
    /// (ex. <c>a => a.Change24h</c>). Les achats et ventes faits entre-temps ne faussent donc pas la variation.
    /// Une crypto sans variation connue compte à son cours actuel. Null si aucune variation n'est connue.
    /// </summary>
    public decimal? ValueBefore(Func<Asset, double?> changePct)
    {
        var open = Open.ToList();
        if (!open.Any(p => changePct(p.Asset) is > -100)) return null;
        return open.Sum(p => changePct(p.Asset) is { } c and > -100 ? p.ValueUsd / (1 + (decimal)c / 100) : p.ValueUsd);
    }

    public double ShareOf(Position p) => TotalValueUsd > 0 ? (double)(p.ValueUsd / TotalValueUsd) : 0;
}

/// <summary>Résultat de la simulation « NEW INVEST » de l'Excel : on ajoute un montant sur une position.</summary>
/// <summary>Résultat d'un palier de vente.</summary>
/// <param name="Percent">Part effectivement vendue à ce palier (réduite si le total dépasse 100 %).</param>
/// <param name="DistancePct">Hausse nécessaire depuis le cours actuel pour atteindre le palier.</param>
public sealed record SellStep(decimal PriceUsd, decimal Percent, decimal Units, decimal ProceedsUsd, decimal GainUsd,
    decimal CumulativePercent, decimal CumulativeProceedsUsd, double? DistancePct, bool Reached);

/// <summary>Plan de vente complet d'une position (paliers triés par prix croissant).</summary>
public sealed record SellPlan(IReadOnlyList<SellStep> Steps, decimal SoldUnits, decimal RemainingUnits, decimal ProceedsUsd,
    decimal GainUsd, decimal RequestedPercent, decimal RemainingValueUsd)
{
    public decimal SoldPercent => Steps.Sum(s => s.Percent);
    public bool OverAllocated => RequestedPercent > 100;
    /// <summary>Produit des ventes + valeur du reste au dernier palier.</summary>
    public decimal TotalValueUsd => ProceedsUsd + RemainingValueUsd;
}

public sealed record InvestSimulation(decimal NewUnits, decimal NewAvgPriceUsd, decimal NewCostBasisUsd, decimal NewValueUsd, double? NewPct);

public static class PortfolioCalculator
{
    /// <summary>En dessous de ce nombre d'unités, une position est considérée comme clôturée.</summary>
    public const decimal Dust = 0.00000001m;

    public static PortfolioResult Compute(IEnumerable<Transaction> transactions, IEnumerable<Asset> assets)
    {
        var positions = assets.ToDictionary(a => a.Id, a => new Position { Asset = a });
        var warnings = new List<string>();
        decimal netFiat = 0;

        Position Pos(int? assetId, Transaction t)
        {
            if (assetId is not { } id || !positions.TryGetValue(id, out var p))
                throw new InvalidOperationException(Loc.F("Opération #{0} du {1:d} : actif manquant.", t.Id, t.Date));
            return p;
        }

        void AddUnits(Position p, int walletId, decimal qty)
        {
            p.UnitsByWallet[walletId] = p.UnitsByWallet.GetValueOrDefault(walletId) + qty;
            if (Math.Abs(p.UnitsByWallet[walletId]) <= Dust) p.UnitsByWallet.Remove(walletId);
        }

        // Retire des unités et renvoie le coût de revient correspondant.
        decimal Dispose(Position p, int walletId, decimal qty, Transaction t)
        {
            if (qty > p.Units + Dust)
            {
                warnings.Add(Loc.F("{0:d} : {1:0.########} {2} cédés alors que seulement {3:0.########} sont détenus.", t.Date, qty, p.Asset.Symbol, p.Units));
                qty = Math.Max(p.Units, 0);
            }
            var cost = p.Units > 0 ? p.CostBasisUsd * (qty / p.Units) : 0;
            p.Units -= qty;
            p.CostBasisUsd -= cost;
            if (p.Units <= Dust) { p.Units = 0; p.CostBasisUsd = 0; }
            AddUnits(p, walletId, -qty);
            return cost;
        }

        foreach (var t in transactions.OrderBy(t => t.Date).ThenBy(t => t.Id))
        {
            switch (t.Kind)
            {
                case TxKind.Buy:
                {
                    var p = Pos(t.AssetInId, t);
                    p.Units += t.QtyIn;
                    p.CostBasisUsd += t.ValueUsd + t.FeeUsd;
                    p.FiatInvestedUsd += t.ValueUsd + t.FeeUsd;
                    AddUnits(p, t.WalletId, t.QtyIn);
                    netFiat += t.ValueUsd + t.FeeUsd;
                    break;
                }
                case TxKind.Sell:
                {
                    var p = Pos(t.AssetOutId, t);
                    var cost = Dispose(p, t.WalletId, t.QtyOut, t);
                    p.RealizedPnlUsd += t.ValueUsd - t.FeeUsd - cost;
                    netFiat -= t.ValueUsd - t.FeeUsd;
                    break;
                }
                case TxKind.Swap:
                {
                    var from = Pos(t.AssetOutId, t);
                    var to = Pos(t.AssetInId, t);
                    var cost = Dispose(from, t.WalletId, t.QtyOut, t);
                    from.RealizedPnlUsd += t.ValueUsd - t.FeeUsd - cost;
                    to.Units += t.QtyIn;
                    to.CostBasisUsd += t.ValueUsd;
                    AddUnits(to, t.WalletId, t.QtyIn);
                    break;
                }
                case TxKind.Transfer:
                {
                    var p = Pos(t.AssetOutId ?? t.AssetInId, t);
                    if (t.ToWalletId is not { } dest)
                    {
                        warnings.Add(Loc.F("{0:d} : transfert de {1} sans wallet de destination, ignoré.", t.Date, p.Asset.Symbol));
                        break;
                    }
                    var sent = t.QtyOut;
                    var received = t.QtyIn > 0 ? t.QtyIn : sent;
                    if (received > sent) received = sent;
                    // Les unités perdues en frais de réseau sortent du portefeuille,
                    // leur coût reste dans le coût de revient (le prix moyen augmente).
                    var lost = sent - received;
                    var held = p.UnitsByWallet.GetValueOrDefault(t.WalletId);
                    if (sent > held + Dust)
                        warnings.Add(Loc.F("{0:d} : transfert de {1:0.########} {2} depuis un wallet qui n'en contient que {3:0.########}.", t.Date, sent, p.Asset.Symbol, held));
                    AddUnits(p, t.WalletId, -sent);
                    AddUnits(p, dest, received);
                    p.Units -= lost;
                    if (p.Units <= Dust) { p.Units = 0; p.CostBasisUsd = 0; }
                    break;
                }
                case TxKind.Reward:
                {
                    var p = Pos(t.AssetInId, t);
                    p.Units += t.QtyIn;
                    p.CostBasisUsd += t.ValueUsd;
                    AddUnits(p, t.WalletId, t.QtyIn);
                    break;
                }
                case TxKind.Staking:
                {
                    // Aucun coût : le coût de revient est inchangé, le prix moyen baisse mécaniquement.
                    var p = Pos(t.AssetInId, t);
                    p.Units += t.QtyIn;
                    p.StakingUnits += t.QtyIn;
                    p.StakingValueAtReceiptUsd += t.ValueUsd;
                    AddUnits(p, t.WalletId, t.QtyIn);
                    break;
                }
            }
        }

        return new PortfolioResult
        {
            Positions = positions.Values
                .Where(p => p.Units > Dust || p.RealizedPnlUsd != 0 || p.FiatInvestedUsd != 0 || p.StakingUnits > 0)
                .OrderByDescending(p => p.ValueUsd).ThenBy(p => p.Asset.Symbol)
                .ToList(),
            Warnings = warnings,
            NetFiatInvestedUsd = netFiat,
        };
    }

    /// <summary>Que se passe-t-il si j'investis <paramref name="amountUsd"/> de plus sur cette position, au prix actuel ?</summary>
    /// <summary>
    /// Plan de vente par paliers : à chaque prix, on vend le pourcentage indiqué des unités détenues aujourd'hui.
    /// La plus-value est calculée au prix moyen d'achat (méthode du coût moyen pondéré). Si la somme des
    /// pourcentages dépasse 100 %, les derniers paliers sont réduits. Le reste est valorisé au dernier palier.
    /// </summary>
    public static SellPlan PlanSales(Position p, IEnumerable<(decimal PriceUsd, decimal Percent)> tiers)
    {
        var ordered = tiers.Where(t => t.PriceUsd > 0 && t.Percent > 0).OrderBy(t => t.PriceUsd).ToList();
        var requested = ordered.Sum(t => t.Percent);
        var steps = new List<SellStep>();
        decimal cumPct = 0, cumProceeds = 0, sold = 0, gain = 0;
        var avg = p.AvgPriceUsd;
        foreach (var (price, pct) in ordered)
        {
            var take = Math.Min(pct, 100 - cumPct);
            if (take <= 0) take = 0;
            var units = p.Units * take / 100;
            var proceeds = units * price;
            var g = proceeds - units * avg;
            cumPct += take;
            cumProceeds += proceeds;
            sold += units;
            gain += g;
            double? dist = p.PriceUsd > 0 ? (double)(price / p.PriceUsd - 1) : null;
            steps.Add(new SellStep(price, take, units, proceeds, g, cumPct, cumProceeds, dist, p.PriceUsd >= price && p.PriceUsd > 0));
        }
        var remaining = Math.Max(0, p.Units - sold);
        var lastPrice = ordered.Count > 0 ? ordered[^1].PriceUsd : p.PriceUsd;
        return new SellPlan(steps, sold, remaining, cumProceeds, gain, requested, remaining * lastPrice);
    }

    public static InvestSimulation? SimulateInvest(Position p, decimal amountUsd)
    {
        if (p.PriceUsd <= 0) return null;
        var units = p.Units + amountUsd / p.PriceUsd;
        var cost = p.CostBasisUsd + amountUsd;
        var value = p.ValueUsd + amountUsd;
        return new InvestSimulation(units, units > 0 ? cost / units : 0, cost, value, cost > 0 ? (double)((value - cost) / cost) : null);
    }
}
