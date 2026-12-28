<p align="center"><img src="store/graphics/icon-512.png" width="96" alt="CryptoDashboard icon"></p>

# CryptoDashboard

**Your crypto portfolio at a glance. Free, no account, no ads, no trackers.**

[Lire en français](README.fr.md)

<p align="center">
  <img src="docs/screenshots/en/dashboard.png" width="23%" alt="Dashboard">
  <img src="docs/screenshots/en/holdings.png" width="23%" alt="Top holdings and wallets">
  <img src="docs/screenshots/en/wallet.png" width="23%" alt="Wallet content">
  <img src="docs/screenshots/en/position.png" width="23%" alt="Crypto details">
</p>

*Screenshots use made-up data.*

## Why CryptoDashboard?

- **Private by design.** Your transactions stay on your device. There is no server and no sign-up: the app only downloads public market data.
- **Works right away.** Prices come from CoinGecko without an API key. A CoinMarketCap key is optional.
- **Open source.** Anyone can check what the app does with your data.

## Features

- **Portfolio:** total value now, 24 hours and 7 days ago, average buy price, realized and unrealized gains, allocation by crypto and by wallet
- **Performance over time**, compared with simply holding bitcoin
- **Transactions:** buys, sells, swaps, transfers, staking and rewards
- **CSV import** from Binance, Coinbase, Kraken and Bitpanda, plus a generic format
- **Price alerts** with notifications, and **tiered sell targets**
- **Market:** top 100, biggest movers, bitcoin dominance, Fear & Greed index
- **Backups:** manual or automatic, to your phone or your cloud folder
- **Home screen widget**, six themes, dollars or euros, English and French
- **Foldables:** the layout adapts when you unfold the phone

## Install on Android

You need Android 8 or later and a 64-bit ARM phone (almost all recent phones).

1. Download the latest `.apk` from the **Releases** page of this repository.
2. Open it and allow the installation when Android asks.

To update, install the new version over the old one: your data is kept. Export a backup first, just in case.

There is also a Windows version, which does not have all the latest Android features yet.

## Build from source

You need the .NET 10 SDK, JDK 17 or 21, and the Android SDK (API 36).

```bash
dotnet workload install maui-android
dotnet publish src/CryptoFolio.Mobile/CryptoFolio.Mobile.csproj -f net10.0-android -c Release
dotnet test tests/CryptoFolio.Tests/CryptoFolio.Tests.csproj
```

The code still uses the project's first name, CryptoFolio:

- `src/CryptoFolio.Core`: data model, calculations, price sources, CSV import, backups
- `src/CryptoFolio.Mobile`: Android app (.NET MAUI)
- `src/CryptoFolio.App`: Windows app (WPF)
- `tests/CryptoFolio.Tests`: automated tests

Detailed technical notes are available [in French](docs/documentation.fr.md).

## Feedback and contributions

Bug reports and ideas are welcome: open an issue or write to cryptodbapp@proton.me. If a CSV file is not recognized, send a few sample lines **with the amounts changed**.

Please open an issue before starting a large change, so we can agree on it first.

## Licence

Copyright © 2026 CryptoDashboard. Released under the [GNU General Public License v3.0](LICENSE): you may use, study, share and modify the app, and any version you distribute must stay under the same licence. Third-party components are listed in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

CryptoDashboard is a tracking tool. It cannot buy or sell crypto, gives no investment advice, and its figures are not a tax report.
