# Documentation technique (français)

Notes détaillées sur CryptoDashboard, dont le nom interne du code est « CryptoFolio » (premier nom du projet). Elles décrivent surtout la version Windows ; pour découvrir l'application, voir le [README](../README.fr.md).

## Lancer l'application

Double-cliquez sur `publish\CryptoFolio.exe`. Il faut le runtime .NET 10 Desktop, qui est installé avec le SDK .NET 10.

Au premier lancement, un écran de bienvenue propose trois choix : **Importer un fichier** (export CSV Binance, Coinbase, Kraken, Bitpanda ou classeur Excel), **Saisir mes achats**, ou **Restaurer une sauvegarde**.

- **Aucun compte, aucune clé** : les cours viennent de CoinGecko (gratuit, sans inscription). Une clé CoinMarketCap reste possible en option (Paramètres) ; en cas d'échec, l'application bascule sur CoinGecko.
- **Confidentialité** : toutes les données restent sur l'appareil. Aucun serveur, aucun compte ; seuls des cours publics sont téléchargés.
- Les cours se mettent à jour automatiquement (15 minutes par défaut). Le bouton **Mettre à jour les cours** (ou `F5`) les rafraîchit tout de suite.

## Nouveautés 1.8 (Android)

- Accueil : valeur du portefeuille il y a 24 h et 7 jours, avec la variation. Calcul : cryptos détenues aujourd'hui, aux cours d'alors (les achats et ventes faits entre-temps ne faussent pas la variation).
- Accueil : toucher une position ouvre son détail ; toucher un wallet / exchange ouvre la liste de ses cryptos.
- Opérations : liste des cryptos modifiable (ajouter, masquer, supprimer celles sans opération).
- L'onglet « Positions » s'appelle « Wallet ».

## Nouveautés 1.5

- Cours sans clé (CoinGecko), clé CoinMarketCap facultative.
- Écran de bienvenue et message de confidentialité.
- Import CSV : Binance (historique des transactions ou des trades), Coinbase, Kraken (ledgers), Bitpanda, et un format générique. Montants convertis en USD au cours du jour (BCE pour les devises, CoinGecko pour les cryptos) ; ré-importer le même fichier ne crée pas de doublons.
- Onglet **Alertes** (1.5.1) : alertes de prix avec répétition (une seule fois, 3 fois, indéfiniment), activation/désactivation par alerte, interrupteur général (coupe aussi la vérification en arrière-plan sur Android pour économiser la batterie), bouton « Supprimer l'alerte » directement dans la notification (Windows et Android). Les paliers de vente atteints déclenchent aussi une notification.
- Performance dans le temps (tableau de bord) : rendement par période hors apports, comparé au bitcoin.
- Sauvegarde automatique : manuelle, à intervalle, à la fermeture de l'application ou après chaque nouvelle opération.
- Widget Android « Valeur du portefeuille ».
- Interface en anglais (Paramètres › Langue · Language ; automatique selon la langue du système).

## Ce que fait l'application

| Écran | Rôle | Équivalent dans l'Excel |
|---|---|---|
| Tableau de bord | Indicateurs, répartition, évolution dans le temps, top positions, valeur par wallet | DashBoard |
| Portefeuille | Positions par crypto (prix moyen, plus/moins-values latentes et réalisées, part, équivalent BTC, objectif) et par wallet | WALLET, KELLY+TOTAL BTC |
| Marché | Top 100 par capitalisation (cours, variations 1 h / 24 h / 7 j, mini-courbe 7 jours), plus fortes hausses et baisses, capitalisation totale, dominance BTC, indice Fear & Greed. Un clic ouvre la fiche de la crypto (variations, historique 1 an, offre, records, votre position, présentation, liens). Source : CoinMarketCap si une clé est enregistrée (environ 3 crédits par actualisation, pas d'historique sur l'offre gratuite), sinon CoinGecko et alternative.me sans clé ; CoinGecko prend le relais si CoinMarketCap ne répond pas | — |
| Opérations | Journal des achats, ventes, swaps, transferts, intérêts de staking et récompenses : la seule chose à saisir | TRANSACTIONS |
| Simulateur | « Et si j'investissais X ? », objectifs de vente par paliers (plusieurs prix, % des unités à vendre à chaque palier), variation globale du marché | Colonnes NEW de WALLET, Valeur finale (1.618) |
| Paramètres | Clé API, mise à jour automatique, import Excel, sauvegarde, wallets | Listes Deroulantes |

- **Calculs :** prix moyen pondéré. Un swap compte comme une vente de la crypto cédée (la plus/moins-value est réalisée) et un achat de la crypto reçue, pour la valeur de l'échange.
- **Staking :** les intérêts de staking s'ajoutent sans coût. Le coût de revient ne change pas, donc le prix moyen baisse. La valeur à la réception est facultative et sert seulement d'information. À l'inverse, une « Récompense » (airdrop, cashback) est comptée à sa valeur de marché.
- **Total investi (€) :** montant de départ (WALLET!B3 de l'Excel, modifiable dans Paramètres) + chaque achat saisi dans l'application, converti au taux EUR/USD enregistré le jour de la saisie. Un achat saisi en € compte pour son montant exact. Les ventes ne réduisent pas ce total.
- **Sauvegarde :** Paramètres › Exporter une sauvegarde produit un fichier `.cfbackup`, une archive zip qui contient la base et la clé API. La clé y est chiffrée en AES-256-GCM avec votre mot de passe (PBKDF2). « Restaurer une sauvegarde » remplace toutes les données puis redémarre l'application. La base précédente est conservée sous le nom `cryptofolio.db.avant-restauration`.
- **Sauvegarde automatique (PC et Android) :** elle se règle dans Paramètres › Sauvegarde automatique. La fréquence est quotidienne, hebdomadaire ou mensuelle. La sauvegarde se fait quand l'application est ouverte et qu'elle est due, puis l'application revérifie toutes les 30 minutes. Une base vide n'est jamais sauvegardée.
  - **Destination sur PC :** n'importe quel dossier, avec un bouton « Google Drive » vers `Mon Drive\CryptoFolio\Sauvegardes` si Google Drive pour ordinateur est installé. Les N dernières sauvegardes sont conservées.
  - **Destination sur Android :** un dossier du téléphone, ou un fichier Google Drive choisi via le sélecteur Android. Ce fichier est mis à jour à chaque fois, et Drive conserve l'historique de ses versions.
  - **Clé API :** elle est incluse, chiffrée avec un mot de passe de sauvegarde conservé dans le coffre de l'appareil.
  - **Où sont les réglages :** ils sont propres à chaque appareil (`auto-backup.json` à côté de la base) et ne sont pas écrasés par une restauration.
- **Réinitialisation :** Paramètres › Réinitialiser efface la base et la clé API, puis redémarre l'application. Une sauvegarde est proposée avant.
- **Hors connexion :** les cours de la dernière mise à jour réussie restent affichés (jamais de valeur à zéro), avec la date et l'heure de cette mise à jour sur l'accueil.
- **Cours :** API CoinMarketCap `quotes/latest`. Une mise à jour coûte 1 crédit, l'offre gratuite suffit. Le taux EUR/USD vient de l'EURC, comme dans l'Excel.
- **Données :** `%LOCALAPPDATA%\CryptoFolio\cryptofolio.db` (SQLite). La clé API est chiffrée avec DPAPI dans `cmc.key`.
- **Paliers de vente :** à chaque prix, on vend le pourcentage indiqué des unités détenues aujourd'hui (total ≤ 100 %). La plus-value est calculée au prix moyen. Les anciens « prix cibles » sont devenus un palier à 100 % lors de la mise à jour 1.3.
- **Thèmes :** Paramètres › Apparence : Noir, Blanc, Bleu ciel, Bleu nuit, Violet sombre, Orange. Le choix est propre à chaque appareil.
- **Raccourcis :** `F5` met à jour les cours, `Ctrl+1` à `Ctrl+6` changent d'onglet. Dans Opérations, `Ctrl+N` crée un achat, `Entrée` modifie l'opération sélectionnée et `Suppr` la supprime.

## Partager l'application

Le fichier `dist\CryptoDashboard-Setup-<version>.exe` (environ 48 Mo) suffit : il contient le runtime .NET, donc il n'y a rien d'autre à installer.

- **Installation :** elle se fait sans droits administrateur, dans le profil de l'utilisateur, avec un raccourci dans le menu Démarrer (raccourci sur le bureau en option). L'application apparaît dans « Applications installées », d'où on peut la désinstaller.
- **Données :** chaque personne part d'une application vide, avec ses propres données et sa propre clé CoinMarketCap gratuite. Le programme d'installation ne contient aucune donnée personnelle.
- **Désinstallation :** les données sont conservées, sauf si l'utilisateur demande de les effacer.
- **Mise à jour :** il suffit de lancer le nouvel installateur par-dessus l'ancien. Les données sont conservées.
- **Avertissement Windows :** l'installateur n'est pas signé numériquement, donc Windows SmartScreen affiche « Windows a protégé votre ordinateur ». Il faut cliquer sur **Informations complémentaires**, puis sur **Exécuter quand même**.

Pour reconstruire l'installateur après une modification (augmentez `<Version>` dans `src/CryptoFolio.App/CryptoFolio.App.csproj`) :

```powershell
pwsh tools/build-installer.ps1
```

Cette commande nécessite Inno Setup 6 (`winget install JRSoftware.InnoSetup`).

## Version Android (optimisée Galaxy Z Fold 6)

Le fichier `dist\CryptoDashboard-<version>.apk` (environ 37 Mo) fonctionne sur Android 8 et plus, avec un processeur ARM 64 bits. C'est le cas de presque tous les téléphones récents.

**Affichage adaptatif**
- **Téléphone plié (écran externe) :** une colonne et une barre d'onglets en bas. Le détail d'une position s'ouvre en plein écran.
- **Téléphone déplié (écran interne, ≥ 600 dp) :** un rail de navigation à gauche, les indicateurs sur 3 ou 4 colonnes, les graphiques côte à côte, la liste et le détail des positions dans deux panneaux, et les opérations sur deux colonnes.
- Plier ou déplier le téléphone ne relance pas l'application : l'écran en cours est conservé.

**Installation sur le téléphone**
1. Copiez l'APK sur le téléphone (câble USB, Google Drive, e-mail…).
2. Ouvrez-le depuis l'application Mes fichiers.
3. Android demande d'autoriser l'installation d'applications inconnues pour cette source : acceptez.
4. Si Play Protect affiche « Application non reconnue », choisissez Plus de détails, puis Installer quand même. L'application n'est pas publiée sur le Play Store.

**Transférer les données du PC**
1. Sur le PC : Paramètres › Exporter une sauvegarde (avec le mot de passe de la clé API).
2. Envoyez le fichier `.cfbackup` sur le téléphone.
3. Sur le téléphone : Paramètres › Restaurer une sauvegarde.

Pour le sens inverse, « Exporter / partager » ouvre le menu de partage d'Android. Chaque appareil garde ses propres données : refaites un export après des saisies importantes.

**Clé API :** elle est conservée dans le coffre sécurisé d'Android (Keystore).

**Widget et alertes en arrière-plan :** le widget « Valeur du portefeuille » (4 × 1, redimensionnable, écran externe comme écran interne) affiche la valeur totale, la variation sur 24 h et l'heure de mise à jour ; un appui ouvre l'application. Même application fermée, les cours sont mis à jour environ toutes les 30 minutes quand le téléphone est connecté : les alertes de prix et paliers de vente atteints s'affichent en notification (autorisation demandée au premier lancement) et le widget est rafraîchi. Android peut retarder ces mises à jour quand le téléphone est en veille ou en mode économie d'énergie.

**Reconstruire l'APK**

```powershell
pwsh tools/build-apk.ps1
```

Il faut d'abord installer, une seule fois :
- le JDK 17 (`winget install Microsoft.OpenJDK.17`) ;
- un SDK .NET 10 propre au projet dans `%LOCALAPPDATA%\Microsoft\dotnet-android`, avec la charge de travail `maui-android` ;
- le SDK Android dans `%LOCALAPPDATA%\Android\Sdk`.

Pour tester l'interface mobile sur ce PC (même code, sans téléphone), il faut d'abord installer la charge de travail `maui-windows` dans le SDK `dotnet-android`. Ensuite, compilez avec la commande ci-dessous, puis lancez `CryptoFolio.Mobile.exe` depuis `bin\Debug\net10.0-windows10.0.19041.0\win-x64` :

```powershell
& "$env:LOCALAPPDATA\Microsoft\dotnet-android\dotnet.exe" build src/CryptoFolio.Mobile -p:CfWindows=true
```

En cas d'erreur, l'application Android enregistre un rapport. Elle l'affiche au lancement suivant, avec un bouton pour le partager.

Le projet `src/CryptoFolio.Mobile` n'est volontairement pas dans `CryptoFolio.sln`, pour que la solution Windows se compile sans les outils Android.

> ⚠ **Clé de signature :** le dossier `android-signing\` contient la clé de signature et son mot de passe. Sauvegardez-le en lieu sûr et ne le partagez pas. Sans lui, une nouvelle version ne pourra pas être installée par-dessus l'ancienne : il faudrait désinstaller, donc exporter les données avant.

## Développement

```powershell
dotnet test
dotnet run --project src/CryptoFolio.App
dotnet publish src/CryptoFolio.App -c Release -o publish
```

- `src/CryptoFolio.Core` : modèle, moteur de calcul, client CoinMarketCap, import Excel (sans interface).
- `src/CryptoFolio.App` : interface WPF (WPF-UI, MVVM avec CommunityToolkit).
- `tests/CryptoFolio.Tests` : tests du moteur de calcul et de l'analyse des réponses de l'API. Pour lancer aussi le test d'import sur un vrai classeur, définissez la variable `CRYPTOFOLIO_XLSM`.

Pour essayer l'application sur une base jetable, définissez la variable `CRYPTOFOLIO_DATA` avec un autre dossier.
