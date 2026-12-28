namespace CryptoFolio.App;

/// <summary>
/// Traductions anglaises des textes partagés PC / mobile (fichiers de CryptoFolio.App/Services liés dans le projet mobile).
/// Clé = texte français exact.
/// </summary>
internal static partial class SharedStrings
{
    public static readonly Dictionary<string, string> En = new(StringComparer.Ordinal)
    {
        // Display (Fmt)
        ["jamais"] = "never",
        ["à l'instant"] = "just now",
        ["il y a {0} min"] = "{0} min ago",
        ["il y a {0} h"] = "{0} h ago",
        ["dddd d MMMM yyyy 'à' HH:mm"] = "dddd, MMMM d, yyyy 'at' h:mm tt",
        ["dd/MM/yyyy 'à' HH:mm"] = "MM/dd/yyyy 'at' h:mm tt",
        ["Cours du {0}"] = "Prices as of {0}",
        ["Cours jamais mis à jour"] = "Prices never updated",

        // Themes
        ["Noir"] = "Black",
        ["Blanc"] = "White",
        ["Bleu ciel"] = "Sky blue",
        ["Bleu nuit"] = "Midnight blue",
        ["Violet sombre"] = "Dark purple",
        ["Orange"] = "Orange",

        // SellPlanner
        ["✓ atteint"] = "✓ reached",
        ["Palier {0}"] = "Tier {0}",
        ["Palier {0} : prix de vente invalide."] = "Tier {0}: invalid sell price.",
        ["Palier {0} : pourcentage invalide (entre 0 et 100)."] = "Tier {0}: invalid percentage (between 0 and 100).",
        ["Aucune position ouverte."] = "No open position.",
        ["{0} {1} · prix moyen {2} · cours {3}"] = "{0} {1} · average price {2} · price {3}",
        ["Ajoutez un ou plusieurs paliers : à chaque prix, la part des unités détenues aujourd'hui que vous comptez vendre."] =
            "Add one or more tiers: at each price, the share of the units held today that you plan to sell.",
        [" ⚠ Total demandé {0:0.##} % : ramené à 100 %."] = " ⚠ Total requested {0:0.##}%: reduced to 100%.",
        [" Il vous restera {0} {1} (≈ {2} au dernier palier)."] = " You will have {0} {1} left (≈ {2} at the last tier).",
        [" Toute la position est vendue."] = " The whole position is sold.",
        ["Vendu : {0:0.##} % ({1} {2}) · encaissé {3} · plus-value {4}."] = "Sold: {0:0.##}% ({1} {2}) · proceeds {3} · gain {4}.",
        ["Le total des paliers fait {0:0.##} % : il ne peut pas dépasser 100 %."] = "The tiers add up to {0:0.##}%: the total cannot exceed 100%.",
        ["Paliers supprimés."] = "Tiers deleted.",
        ["✓ Paliers enregistrés."] = "✓ Tiers saved.",
        ["1 palier"] = "1 tier",
        ["{0} paliers"] = "{0} tiers",
        ["tous atteints"] = "all reached",
        ["Aucun palier enregistré pour l'instant."] = "No tiers saved yet.",
        ["Si tous les paliers sont atteints : {0} encaissés, plus-value {1}."] = "If all tiers are reached: {0} in proceeds, gain {1}.",

        // MarketBoard
        ["détenue"] = "held",
        ["Capitalisation"] = "Market cap",
        ["Hausse 24 h"] = "Top gainers 24 h",
        ["Baisse 24 h"] = "Top losers 24 h",
        ["Hausse 7 j"] = "Top gainers 7 d",
        ["Baisse 7 j"] = "Top losers 7 d",
        ["Volume 24 h"] = "24h volume",
        ["Top 100"] = "Top 100",
        ["Mes cryptos"] = "My cryptos",
        ["Tri : {0}"] = "Sort: {0}",
        ["CoinMarketCap indisponible ({0}) : données CoinGecko affichées."] = "CoinMarketCap unavailable ({0}): showing CoinGecko data.",
        ["Données de marché indisponibles : {0}"] = "Market data unavailable: {0}",
        ["Données {0} · {1}"] = "{0} data · {1}",
        ["Capitalisation totale"] = "Total market cap",
        ["{0} sur 24 h"] = "{0} over 24 h",
        ["{0:N0} cryptos suivies"] = "{0:N0} cryptos tracked",
        ["Dominance BTC"] = "BTC dominance",
        ["{0} cryptos affichées · {1} de vos cryptos sont dans le top 100"] = "{0} cryptos shown · {1} of your cryptos are in the top 100",
        [" ({0} hors classement)"] = " ({0} outside the ranking)",

        // CoinSheet
        ["Rang n° {0}"] = "Rank #{0}",
        ["Source : {0}"] = "Source: {0}",
        [" (offre gratuite : pas d'historique des prix)"] = " (free plan: no price history)",
        ["Informations détaillées indisponibles : {0}"] = "Detailed information unavailable: {0}",
        ["90 jours"] = "90 days",
        ["Valorisation totale (diluée)"] = "Fully diluted valuation",
        ["Plus bas / haut 24 h"] = "24 h low / high",
        ["En circulation"] = "Circulating supply",
        [" ({0:P0} du maximum)"] = " ({0:P0} of max supply)",
        ["Offre totale"] = "Total supply",
        ["Offre maximale"] = "Max supply",
        ["illimitée / non définie"] = "unlimited / not defined",
        ["Record historique"] = "All-time high",
        [" le {0:dd/MM/yyyy}"] = " on {0:MM/dd/yyyy}",
        ["Écart avec le record"] = "Change from all-time high",
        ["Plus bas historique"] = "All-time low",
        ["Lancement"] = "Launch",
        ["Chargement…"] = "Loading…",
        ["Pas de description disponible."] = "No description available.",
        ["Vous détenez {0} {1} · valeur {2} · prix moyen {3} · plus/moins-value {4} ({5})"] =
            "You hold {0} {1} · value {2} · average price {3} · unrealized gain/loss {4} ({5})",
        ["Cours sur 30 jours"] = "Price over 30 days",
        ["Cours sur 3 mois"] = "Price over 3 months",
        ["Cours sur 1 an"] = "Price over 1 year",

        // PerformanceBoard
        ["Rendement de chaque période hors apports et retraits (vos achats ne comptent pas comme un gain). " +
         "« Bitcoin » : variation du BTC sur la même période, c'est-à-dire ce qu'aurait fait un portefeuille « tout en BTC ». " +
         "Calculé à partir de l'historique enregistré à chaque mise à jour des cours."] =
            "Return for each period excluding deposits and withdrawals (your purchases do not count as a gain). " +
            "“Bitcoin”: change in BTC over the same period, i.e. what an “all-in BTC” portfolio would have done. " +
            "Calculated from the history recorded at each price update.",
        ["Historique disponible depuis le {0:dd/MM/yyyy} seulement. "] = "History only available since {0:MM/dd/yyyy}. ",
        ["Depuis le {0:dd/MM/yyyy HH:mm}. "] = "Since {0:MM/dd/yyyy h:mm tt}. ",
        ["Apports nets sur la période : {0}."] = "Net deposits over the period: {0}.",

        // ImportSummary
        ["Le fichier est lu sur cet appareil uniquement. Seuls des cours publics (CoinGecko, taux de change de la BCE) sont téléchargés " +
         "pour convertir les montants en dollars : aucune donnée personnelle n'est envoyée."] =
            "The file is read on this device only. Only public prices (CoinGecko, ECB exchange rates) are downloaded " +
            "to convert amounts to dollars: no personal data is sent.",
        ["achat(s)"] = "buy(s)",
        ["vente(s)"] = "sell(s)",
        ["échange(s) crypto/crypto"] = "crypto/crypto swap(s)",
        ["intérêt(s) de staking"] = "staking reward(s)",
        ["récompense(s)"] = "reward(s)",
        ["opération(s)"] = "transaction(s)",
        ["Fichier {0} : {1} opération(s) sur {2} crypto(s)"] = "{0} file: {1} transaction(s) across {2} crypto(s)",
        [", du {0:dd/MM/yyyy} au {1:dd/MM/yyyy}"] = ", from {0:MM/dd/yyyy} to {1:MM/dd/yyyy}",
        ["{0} dépôt(s), retrait(s) ou transfert(s) ignorés : ils ne changent pas la valeur de votre portefeuille."] =
            "{0} deposit(s), withdrawal(s) or transfer(s) skipped: they do not change the value of your portfolio.",
        ["{0} ligne(s) non reconnue(s) ignorée(s)."] = "{0} unrecognized line(s) skipped.",
        ["{0} opération(s) sans montant dans le fichier : valeur estimée au cours du jour (ou au cours actuel au-delà d'un an). Vous pourrez la corriger dans le journal."] =
            "{0} transaction(s) without an amount in the file: value estimated at that day's price (or the current price beyond one year). You can correct it in the journal.",
        ["Remarques :"] = "Notes:",
        ["Les opérations déjà importées (même fichier importé deux fois) sont ignorées automatiquement."] =
            "Transactions already imported (same file imported twice) are skipped automatically.",

        // AlertsBoard
        ["Vous êtes prévenu par une notification quand un cours franchit le seuil choisi. Les paliers de vente du simulateur " +
         "déclenchent aussi une notification quand ils sont atteints. Les cours sont vérifiés à chaque mise à jour."] =
            "You get a notification when a price crosses the chosen threshold. The simulator's sell tiers " +
            "also trigger a notification when they are reached. Prices are checked at each update.",
        ["au-dessus de"] = "above",
        ["en dessous de"] = "below",
        ["Prix ({0})"] = "Price ({0})",
        ["cours actuel {0}"] = "current price {0}",
        ["✓ Atteinte le {0}"] = "✓ Reached on {0}",
        ["En attente · "] = "Pending · ",
        ["Le cours est déjà au-dessus de ce prix."] = "The price is already above this level.",
        ["Le cours est déjà en dessous de ce prix."] = "The price is already below this level.",
        ["Une seule fois"] = "Once",
        ["3 fois"] = "3 times",
        ["Indéfiniment"] = "Indefinitely",
        ["Indéfiniment · {0} envoyée(s)"] = "Indefinitely · {0} sent",
        ["{0} fois · {1} envoyée(s)"] = "{0} times · {1} sent",
        ["Désactivée"] = "Disabled",
        ["Désactiver"] = "Disable",
        ["Réactiver"] = "Re-enable",
        ["En attente"] = "Waiting",
        ["Dernière notification le {0}"] = "Last notification on {0}",
        ["{0} alerte(s) active(s) · {1} palier(s) de vente surveillé(s)"] = "{0} active alert(s) · {1} sell tier(s) watched",
        ["Alertes coupées : aucune notification."] = "Alerts are off: no notifications.",
        ["Coupez les alertes pour économiser la batterie : plus aucune vérification en arrière-plan ni notification. Vos alertes sont conservées."] = "Turn alerts off to save battery: no more background checks or notifications. Your alerts are kept.",
        ["Alertes"] = "Alerts",
        ["Alertes activées"] = "Alerts on",
        ["Supprimer l'alerte"] = "Delete alert",
        ["Notifications"] = "Notifications",
        ["Nouvelle alerte"] = "New alert",
        ["Me prévenir quand"] = "Notify me when",
        ["Répéter"] = "Repeat",
        ["Mes alertes"] = "My alerts",        ["Version {0}"] = "Version {0}",
        ["Version du {0}"] = "Released {0}",
        ["d MMMM yyyy"] = "MMMM d, yyyy",
        ["Suivi de portefeuille crypto, sans compte ni serveur : vos données restent sur votre appareil."] = "Crypto portfolio tracker, with no account and no server: your data stays on your device.",
        ["Cours : CoinGecko (gratuit, sans inscription) ou CoinMarketCap avec votre clé. Indice Fear & Greed : alternative.me. Taux de change historiques : Banque centrale européenne (frankfurter.app). Icônes : Material Icons, police Open Sans."] = "Prices: CoinGecko (free, no sign-up) or CoinMarketCap with your key. Fear & Greed index: alternative.me. Historical exchange rates: European Central Bank (frankfurter.app). Icons: Material Icons, Open Sans font.",
        ["CryptoDashboard est un outil de suivi : il ne donne pas de conseil en investissement, et ses calculs de plus-values ne sont pas des montants à déclarer aux impôts."] = "CryptoDashboard is a tracking tool: it gives no investment advice, and its gain calculations are not amounts to report for taxes.",
        ["Contact, suggestions et signalement de bugs :"] = "Contact, suggestions and bug reports:",
        ["Aide"] = "Help",
        ["À propos"] = "About",
        ["Guide d’utilisation"] = "User guide",
        ["Ouvrir le guide d’utilisation"] = "Open the user guide",
        ["Toutes les fonctions expliquées pas à pas : démarrage, import, opérations, alertes, sauvegardes…"] = "Every feature explained step by step: getting started, import, transactions, alerts, backups…",
        ["Écrire un e-mail"] = "Send an email",    };
}
