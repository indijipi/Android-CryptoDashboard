<p align="center"><img src="store/graphics/icon-512.png" width="96" alt="Icône de CryptoDashboard"></p>

# CryptoDashboard

**Votre portefeuille crypto en un coup d'œil. Gratuit, sans compte, sans publicité, sans traceur.**

[Read in English](README.md)

<p align="center">
  <img src="docs/screenshots/fr/dashboard.png" width="23%" alt="Accueil">
  <img src="docs/screenshots/fr/holdings.png" width="23%" alt="Principales positions et wallets">
  <img src="docs/screenshots/fr/wallet.png" width="23%" alt="Contenu d’un wallet">
  <img src="docs/screenshots/fr/position.png" width="23%" alt="Détail d’une crypto">
</p>

*Les captures d'écran montrent des données fictives.*

## Pourquoi CryptoDashboard ?

- **Respectueux de votre vie privée.** Vos opérations restent sur votre appareil. Il n'y a ni serveur ni inscription : l'application télécharge seulement des données de marché publiques.
- **Prêt à l'emploi.** Les cours viennent de CoinGecko, sans clé API. Une clé CoinMarketCap est facultative.
- **Code ouvert.** Chacun peut vérifier ce que l'application fait de vos données.

## Fonctions

- **Portefeuille :** valeur actuelle, il y a 24 h et il y a 7 jours, prix moyen d'achat, plus-values latentes et réalisées, répartition par crypto et par wallet
- **Performance dans le temps**, comparée au simple fait de détenir du bitcoin
- **Opérations :** achats, ventes, swaps, transferts, staking et récompenses
- **Import CSV** depuis Binance, Coinbase, Kraken et Bitpanda, plus un format générique
- **Alertes de prix** avec notifications, et **objectifs de vente par paliers**
- **Marché :** top 100, plus fortes variations, dominance du bitcoin, indice Fear & Greed
- **Sauvegardes** manuelles ou automatiques, sur le téléphone ou dans votre cloud
- **Widget**, six thèmes, dollars ou euros, français et anglais
- **Téléphones pliables :** l'affichage s'adapte quand vous dépliez l'écran

## Installer sur Android

Il faut Android 8 ou plus récent et un téléphone ARM 64 bits (presque tous les téléphones récents).

1. Téléchargez le dernier `.apk` depuis la page **Releases** de ce dépôt.
2. Ouvrez-le et autorisez l'installation quand Android le demande.

Pour mettre à jour, installez la nouvelle version par-dessus l'ancienne : vos données sont conservées. Exportez d'abord une sauvegarde, par précaution.

Il existe aussi une version Windows, qui n'a pas encore toutes les dernières fonctions d'Android.

## Compiler l'application

Il faut le SDK .NET 10, le JDK 17 ou 21 et le SDK Android (API 36).

```bash
dotnet workload install maui-android
dotnet publish src/CryptoFolio.Mobile/CryptoFolio.Mobile.csproj -f net10.0-android -c Release
dotnet test tests/CryptoFolio.Tests/CryptoFolio.Tests.csproj
```

Le code utilise encore le premier nom du projet, CryptoFolio :

- `src/CryptoFolio.Core` : données, calculs, sources des cours, import CSV, sauvegardes
- `src/CryptoFolio.Mobile` : application Android (.NET MAUI)
- `src/CryptoFolio.App` : application Windows (WPF)
- `tests/CryptoFolio.Tests` : tests automatiques

Des notes plus détaillées se trouvent dans la [documentation technique](docs/documentation.fr.md).

## Retours et contributions

Signalez un problème ou proposez une idée en ouvrant une « issue » ou en écrivant à cryptodbapp@proton.me. Si un fichier CSV n'est pas reconnu, envoyez quelques lignes d'exemple **en changeant les montants**.

Avant une modification importante, ouvrez d'abord une « issue » pour en discuter.

## Licence

Copyright © 2026 CryptoDashboard. Application publiée sous [licence publique générale GNU v3.0](LICENSE) : vous pouvez l'utiliser, l'étudier, la partager et la modifier, et toute version que vous distribuez doit rester sous la même licence. Les composants tiers sont listés dans [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

CryptoDashboard est un outil de suivi. Il ne permet pas d'acheter ou de vendre des cryptos, ne donne pas de conseil en investissement, et ses chiffres ne constituent pas une déclaration fiscale.
