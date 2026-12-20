# STS — Roadmap

## 🐛 Bugs connus

### Plugin Dalamud
- [ ] Les boutons de roll bypassent `StartRoll()`/`StartReroll()` → toujours en mode Internal RNG
- [ ] Advantage/Disadvantage non supporté en mode GameRandom (second jeu de dés jamais sourcé depuis le jeu)
- [ ] Mode remote : `_selectedId` pointe vers un Id local qui n'existe pas côté serveur
- [ ] `PUT RemoteCharacterRepository` ignore le statut de la réponse
- [ ] Portrait modifié depuis le site ne s'affiche qu'au redémarrage du plugin (cache de session — v2 : bouton refresh ou TTL)

### API
- [ ] `UserRepository.CreateAsync` : `catch { return null; }` avale les exceptions sans log

### Doc de dev
- [ ] README : port API incorrect (7144 au lieu de 50310), admin servi par l'API renvoie 404 sur ses fichiers en local

---

## 🎯 V1 — Features en attente

Objectif : fiche personnage complète et utilisable en event.

- [x] **Image de personnage** — upload depuis STS.Web et le plugin Dalamud, affichée sur la fiche
- [x] **Stats visibles** — rang, palier, rerolls, réputation, avoirs de compagnie
- [x] **Capacités par rang** — liste rang 1, rang 2, rang 3 avec descriptions
- [x] **Traits** — liste des traits équipés avec descriptions
- [x] **Possessions uniques** — liste dédiée (distincte de l'inventaire général)
- [ ] **Export depuis STS.Admin** — PDF, Markdown, JSON par fiche
- [x] **Amélioration visuelle STS.Web** — rendu fiche plus riche, mise en page soignée
- [x] **Session persistante STS.Web** — localStorage pour le JWT
- [ ] **Vue fiches dans STS.Admin** — liste de toutes les fiches + modération (certifications, rang)

---

## 🗃️ Données
- [ ] Corrections des incohérences dans `data.json` (surfacées via l'admin UI)
- [ ] Fichiers d'exemple pour `STS.Api/data/*.json` (actuellement versionnés et modifiés à chaque test local)
- [ ] Migration `users.json` → SQLite
- [ ] Migration `characters.json` → SQLite
- [ ] Migration `data.json` (données de référence) → SQLite
- [ ] Migration `quick-links.json` + `site-settings.json` → SQLite
- [ ] Migration des données de référence (jobs / traits / capacités) → SQLite

---

## 🐳 Infrastructure
- [x] Configuration Docker (API + Admin + Discord bot)
- [x] Déploiement sur VPS OVH + nom de domaine (Nginx reverse proxy)
- [x] Ports Docker limités à `127.0.0.1`
- [x] Rate limiting sur `/api/auth/login` (5 req/min/IP + 4 BCrypt simultanés)
- [x] ForwardedHeaders configurés pour Nginx
- [x] Migration .NET 10 (tous les projets + Dockerfile + CI)
- [ ] Environnement de staging / review
- [ ] Procédure de lancement local (Docker / dotnet run) documentée et testée
- [ ] Dockerfile : supprimer `COPY STS.Api/data.json ./data.json` (fichier obsolète, ne sert plus)

---

## 🔌 Plugin Dalamud
- [x] `RemoteJsonDataSource` + `CachedDataSource` — consommation de l'API
- [x] `LocalCharacterRepository` async — fiches personnages locales
- [x] Use cases character async — pattern cache UI pour le render thread ImGui
- [x] `RemoteCharacterRepository` — synchronisation fiches depuis l'API, filtre sur `UserId`
- [x] Auth du plugin vers l'API (`ILoginUseCase`, `ILogoutUseCase`, `IGetTokenUseCase`, `AuthState`)
- [x] **Portraits** — affichage (cache mémoire, textures Dalamud), upload (local + remote), suppression avec la fiche
- [ ] 🖼️ Portrait capture — détection GPOSE via `ICondition` (déféré)

---

## 👤 Authentification & Utilisateurs
- [x] Auth unifiée admin/member (`POST /api/auth/login`, JWT avec rôle)
- [x] Seed admin au démarrage depuis `appsettings`
- [x] Validation des secrets au démarrage (JWT + mot de passe admin, placeholder + longueur min)
- [x] Gestion des utilisateurs dans STS.Admin (créer, reset mot de passe, supprimer)
- [x] Login modal dans STS.Web (`AuthService` avec parsing JWT)
- [x] Cookie/localStorage — persister le JWT + username après refresh
- [ ] Modération officier — rôle intermédiaire entre admin et member

---

## 📋 Fiches personnages
- [x] Modèle `Character` avec `UserId` (rétrocompat plugin)
- [x] API CRUD personnages avec contrôle d'accès centralisé (`CharacterAccess`)
- [x] Limite de création côté serveur (1 max member, 8 max admin — `CharacterLimits`)
- [x] Liste et détail des fiches sur STS.Web (données de référence résolues)
- [x] Création de fiche sur STS.Web et dans le plugin
- [x] Édition complète sur STS.Web (traits, compétences, certifications, inventaire)
- [ ] Synchronisation des fiches persos → Discord

---

## 📡 Synchronisation Discord
- [ ] Synchronisation des données de référence (jobs / traits / capacités) → Discord

---

## 🎲 Gameplay (à affiner)
- [ ] Historique des jets par personnage / session
- [ ] Notion de session active avec GM désigné

---

## 🔔 Temps réel (à étudier)
- [ ] Notification Plugin ← Discord/Site lors d'un jet distant

---

## 🧪 Technique transverse
- [x] Tests STS.Domain.Tests (domain : use cases, limites, CharacterAccess, CharacterImageRules)
- [x] Tests STS.Api.Tests (infrastructure : AtomicFile, DataService chargement, FileSystemCharacterImageStorage, SecretValidator)
- [x] Tests STSPlugin.Tests (logique plugin pure : PortraitCache, décorateur suppression)
- [ ] Tests des repositories JSON de l'API (CharacterRepository, UserRepository)
- [ ] Tests de AdminSeedService / SeedAdminUseCase
- [ ] Tests pour HttpDataSource
- [x] Audit architectural traité (namespaces restants au fil de l'eau)
- [ ] Mise à jour du `CLAUDE.md` à chaque évolution majeure
