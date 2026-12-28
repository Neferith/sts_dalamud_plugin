# STSPlugin — Système Très Simple

> Outil de roleplay pour la guilde **La Nouvelle Lune** sur Final Fantasy XIV.

Le **Système Très Simple (STS)** est un système de jets de dés minimaliste conçu pour les events de roleplay. Ce dépôt contient l'ensemble de la suite d'outils associée : plugin Dalamud, API backend, interface d'administration et site joueurs.

---

## Projets

| Projet | Description |
|--------|-------------|
| `STSPlugin` | Plugin Dalamud — jets de dés en jeu, gestion des fiches personnages |
| `STS.Domain` | Bibliothèque partagée — modèles des règles, DataSource, repositories de données de référence |
| `STS.Domain.Dice` | Moteur de dés — jets, rerolls, effets des traits et des objets |
| `STS.Domain.Content` | Bibliothèque partagée — règles, QuickLinks, SiteSettings, données de référence |
| `STS.Domain.Character` | Bibliothèque partagée — modèle Character, use cases, ICharacterRepository |
| `STS.Domain.User` | Bibliothèque partagée — modèle User (Admin/Member), auth, IUserRepository |
| `STS.Export` | Exports d'une fiche — PDF, fiche MJ, fiche de job, Discord |
| `STS.Domain.Tests`, `STS.Api.Tests`, `STSPlugin.Tests` | Tests xUnit — domaine, API et admin, logique du plugin |
| `STS.Infrastructure` | Accès aux données — EF Core, SQLite, migrations |
| `STS.Api` | API ASP.NET Core — auth JWT unifiée, CRUD complet, fiches personnages |
| `STS.Admin` | Interface d'administration Blazor WASM — CRUD contenu + gestion utilisateurs |
| `STS.Web` | Site joueurs Blazor WASM — home, règles, fiches personnages, auth membre |
| `STS.Discord` | Bot Discord — synchronisation des posts de règles |
| `SceneLog`, `SceneLog.Domain`, `SceneLog.Tests` | Second plugin Dalamud — enregistrement des scènes RP |

### Architecture des couches

```
UI (STSPlugin / STS.Admin / STS.Web)
    └── Use Cases (STS.Domain.* — interfaces + implémentations partagées)
            └── Repositories (interfaces partagées dans STS.Domain)
                    └── Infrastructure (STS.Api → JSON/SQLite ; STS.Web → HTTP)
                            └── Domain Models (STS.Domain.* — purs, sans dépendances)
```

**Principe clé :** les implémentations de use cases et repositories sont partagées entre les projets. Seul le source de données (JSON, HTTP, SQLite) change selon le contexte.

---

## Plugin Dalamud (STSPlugin)

### Prérequis

- Final Fantasy XIV avec [XIVLauncher](https://goatcorp.github.io/) et Dalamud installés
- .NET 10 SDK

### Installation

1. Ajouter l'URL du repo custom dans XIVLauncher :
   ```
   https://raw.githubusercontent.com/Neferith/sts_dalamud_plugin/master/repo.json
   ```
2. Chercher **STSPlugin** dans le gestionnaire de plugins et l'installer.

### Fonctionnalités

- Jets de dés STS (Normal / Avantage / Désavantage), par le `/random` du jeu ou par le plugin
- Type d'attaque et de défense (mêlée, à distance, magique), demandé au lancer si l'action ne le fixe pas
- Traits, certifications d'environnement et objets appliqués tout seuls, avec leur nom dans le résultat
- Modificateur MJ (+/-3), bonus ponctuel et reroll reçu d'un allié
- Rerolls selon le rang, et rerolls liés à une action
- Onglet Combat : postures, traits pour un seul jet, utilisations par combat et par event
- Actions personnalisées et barre de raccourcis
- Historique des jets
- Fiches personnages : création, édition complète, portrait, avoirs de compagnie, objets comptés ou à effet, copie pour Discord
- Mode local (JSON) ou remote (API) configurable depuis les settings
- Auth joueur — login unique depuis les settings, JWT renouvelé automatiquement
- Sync des fiches depuis l'API avec filtre sur l'utilisateur connecté
- Cache disque pour le mode remote (fallback offline)

### Commandes

| Commande | Description |
|----------|-------------|
| `/sts` | Ouvre la fenêtre principale |
| `/sts roll` | Lance un jet libre |
| `/sts roll attaque magique` | Lance une action. La précision (« magique ») n'est utile que si l'action la demande |
| `/sts reroll` | Relance le dernier jet |
| `/sts quickbar` | Ouvre la barre de raccourcis |
| `/sts config` | Ouvre la configuration |

---

## SceneLog

SceneLog est un second plugin Dalamud dans **le même dépôt** que STSPlugin. Il enregistre les scènes RP depuis le chat, les nettoie et les exporte en Markdown, HTML ou Discord. Son installation utilise la même URL de dépôt personnalisé que STSPlugin ; les deux plugins peuvent être installés ensemble ou séparément.

### Commandes

| Commande | Description |
|----------|-------------|
| `/scenelog` | Ouvre ou ferme SceneLog |
| `/scenelog start [titre]` | Démarre une scène, avec un titre facultatif |
| `/scenelog pause` | Met la scène en pause |
| `/scenelog resume` | Reprend la scène |
| `/scenelog stop` | Arrête la scène |
| `/scenelog config` | Ouvre les réglages |

Les données sont stockées dans `%AppData%\XIVLauncher\pluginConfigs\SceneLog`.

**Confidentialité :** SceneLog fonctionne **100 % localement**. Rien n'est envoyé sur le réseau et les messages restent sur votre machine. Prévenez les autres joueurs avant d'enregistrer une scène les concernant.

### Publier SceneLog

Les releases sont indépendantes : `v25.5.0` publie STSPlugin, l'API et le site, tandis que `scenelog-1.0.0` publie SceneLog seul. Le workflow SceneLog ne marque jamais sa release comme `latest`, afin de ne pas remplacer la release utilisée par STSPlugin.

1. Changer la version dans `SceneLog/SceneLog.csproj` **et** `SceneLog.Domain/SceneLog.Domain.csproj` (quatre nombres, le quatrième toujours `0`), puis fusionner sur `master`.
2. Dans GitHub Actions, lancer manuellement le workflow **SceneLog** pour un essai. Il produit un artifact `scenelog.zip`, sans créer de release.
3. Poser le tag `scenelog-X.Y.Z` et attendre la release. Le workflow vérifie que le manifeste produit porte la version `X.Y.Z.0` et publie `scenelog.zip`.
4. Depuis la racine du dépôt, lancer :
   ```powershell
   powershell -ExecutionPolicy Bypass -File tools\Update-SceneLogRepo.ps1
   ```
   puis relire `repo.json` et pousser ce fichier sur `master`. Le script vérifie que le zip est en ligne ; `-SkipOnlineCheck` est réservé aux essais. Pour un essai sur une copie, utiliser `-RepoFile` avec le chemin de cette copie.

---

## Stack web

### Architecture

```
https://nlrp.fr          → STS.Web   (site joueurs — Nouvelle Lune)
https://admin.nlrp.fr    → STS.Admin (backoffice)
https://api.nlrp.fr      → STS.Api   (API REST)
```

### Auth

- Endpoint unique `POST /api/auth/login` — retourne un JWT avec rôle `admin` ou `member`
- Compte admin initialisé depuis `appsettings` au démarrage (`AdminSeedService`)
- Les membres sont créés depuis STS.Admin
- STS.Web : session gardée dans le localStorage du navigateur

### Prérequis

- Docker & Docker Compose
- .NET 10 SDK

### Configuration

Créer un fichier `.env` à la racine (ne jamais commiter) :

```env
JWT_SECRET=your_jwt_secret_here
ADMIN_USERNAME=your_admin_username
ADMIN_PASSWORD=your_admin_password
DISCORD_BOT_TOKEN=your_discord_bot_token
```

Un `.env.example` est fourni comme référence.

### Build & déploiement

```bash
docker build -f Dockerfile -t sts-api:latest .
docker build -f Dockerfile.web -t sts-web:latest .
docker compose up -d
```

---

## Développement local

### STS.Api + STS.Admin

```bash
cd STS.Api
dotnet run
```

API sur `http://localhost:50310` (ou `https://localhost:50309`) — Swagger sur `http://localhost:50310/swagger`.

> **Note dev local :** créer le dossier `STS.Api/data/` avant le premier démarrage, ou s'assurer que `appsettings.Development.json` pointe vers des chemins relatifs existants (`"data/users.json"`, etc.). Les fichiers JSON sont créés automatiquement au premier write, mais le dossier parent doit exister.

### STS.Web

```bash
cd STS.Web
dotnet run
```

Site sur `http://localhost:5017` (ou `https://localhost:7144` avec le profil https).

### Tests

À la racine du dépôt, pour toute la solution :

```bash
dotnet test
```

---

## Base de données

### Fichiers JSON (utilisateurs, personnages, QuickLinks, SiteSettings)

Persistés dans le volume `/data/` — créés automatiquement au premier write.

```
/data/data.json
/data/users.json
/data/characters.json
/data/quick-links.json
/data/site-settings.json
```

> **Note** : `data.json` ne sert plus qu'aux plugins jusqu'à la version 25.5, par `GET /api/data`. Il est figé : l'admin ne le modifie plus.

### SQLite (règles du site et données de référence)

Les jobs, traits, compétences, actions, types d'action et caractéristiques sont en base. L'admin les modifie, `GET /api/v2/data` les distribue.

L'API crée les tables au démarrage, mais **ne les remplit jamais d'elle-même**. L'import se lance à la main. Il ajoute ce qui manque, ne supprime rien, et garde les éléments modifiés dans l'admin. Avec `--replace`, ceux qui diffèrent du fichier sont remplacés :

```bash
# Sur le VPS
docker exec sts-api dotnet STS.Api.dll import-reference --check   # essai, n'écrit rien
docker exec sts-api dotnet STS.Api.dll import-reference
docker exec sts-api dotnet STS.Api.dll import-reference --replace

# En développement
cd STS.Api
dotnet run -- import-reference --replace
```

Les fiches de la 25.5 se convertissent de la même façon : les anciens traits de connaissance deviennent des certifications. Une copie de `characters.json` est faite avant, et la commande peut être relancée.

```bash
docker exec sts-api dotnet STS.Api.dll convert-characters --check   # essai, n'écrit rien
docker exec sts-api dotnet STS.Api.dll convert-characters
```

Le contenu vient de `STS.Domain/Data/reference.json`. Pour y reprendre les modifications faites dans l'admin : `tools\Update-ReferenceData.ps1`.

Ajouter une migration :

```bash
cd STS.Infrastructure
dotnet ef migrations add NomExplicatif --context StsDbContext
```

> ⚠️ Ne jamais modifier une migration déjà appliquée en production.

---

## État d'avancement

### ✅ Terminé

- **STS.Domain** — actions structurées, conditions d'effets, DataSource partagée (`IDataSource`, `LocalJsonDataSource`, `RemoteJsonDataSource`, `CachedDataSource`), repositories de données de référence partagés (`TraitRepository`, `JobRepository`, `AbilityRepository`, `ActionRepository`)
- **STS.Domain.Dice** — moteur de dés, rerolls, effets
- **STS.Domain.Character** — modèle `Character`, points et armes, règles d'équipement, certifications, objets, `ICharacterRepository`, use cases
- **STS.Domain.User** — modèle `User` (enum `UserRole`), `IUserRepository`, `IPasswordHasher`, use cases auth + seed admin
- **STS.Domain.Content** — règles, QuickLinks, SiteSettings
- **STS.Domain.Tests** — suite xUnit + FluentAssertions, fakes handwritten
- **STS.Api** — auth JWT unifiée (admin/member), CRUD personnages, CRUD utilisateurs, seed admin au démarrage, `UserRepository` + `CharacterRepository` JSON thread-safe
- **STS.Admin** — auth JWT, modération des fiches, pages CRUD (jobs, traits, capacités, actions, types d'action, caractéristiques, règles, images, Discord, **utilisateurs**)
- **STS.Web** — auth membre (login modal, `AuthService` avec parsing JWT), fiches personnages (liste, détail, création, édition complète), `HttpDataSource` avec pre-load, repositories partagés
- **STSPlugin** — fiches personnages async (`LocalCharacterRepository` + `RemoteCharacterRepository`), auth joueur (`ILoginUseCase`, `ILogoutUseCase`, `IGetTokenUseCase`, `AuthState`), use cases async, pattern cache UI pour le render thread ImGui, mode local/remote configurable, sync depuis l'API
- **STS.Discord** — pattern décorateur sur les use cases post
- **Docker + CI/CD** — pipeline GitHub Actions, déploiement OVH VPS, Nginx HTTPS

### 🔄 En cours / À venir

- **Modération officier** — certains champs de fiche verrouillés (certifications)
- **Migration SQLite** — QuickLinks, SiteSettings, users et characters
- **Widget "Dernières mises à jour"** sur la home STS.Web
- **Portrait capture** dans le plugin (GPOSE via `ICondition`)

Bugs connus et suite prévue : [STS_ROADMAP.md](STS_ROADMAP.md).

---

## Licence

[GNU Affero General Public License v3.0](LICENSE.md)