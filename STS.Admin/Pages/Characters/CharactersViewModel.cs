using Sts.Admin.Services;
using Sts.Admin.Models;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.DataSource;

namespace Sts.Admin.ViewModels;

/// <summary>ViewModel de la page de gestion des fiches personnages.</summary>
public sealed class CharactersViewModel(ApiClient api)
{
    // ── Liste ─────────────────────────────────────────────────────────────────

    public List<Character> Characters { get; private set; } = [];
    public Dictionary<Guid, string> UserNames { get; private set; } = [];
    public bool IsLoading { get; private set; }
    public string? Error { get; private set; }
    public string? Success { get; private set; }
    public Action? OnStateChanged { get; set; }

    // ── Filtres & tri ─────────────────────────────────────────────────────────

    public string Search { get; set; } = string.Empty;
    public string FilterRank { get; set; } = string.Empty;
    public string SortBy { get; private set; } = "name";
    public bool SortAsc { get; private set; } = true;

    public IReadOnlyList<Character> Filtered
    {
        get
        {
            var q = Characters.AsEnumerable();

            if (!string.IsNullOrWhiteSpace(Search))
            {
                var s = Search.Trim().ToLowerInvariant();
                q = q.Where(c =>
                    c.Name.ToLowerInvariant().Contains(s) ||
                    (c.UserId.HasValue && UserNames.TryGetValue(c.UserId.Value, out var u) &&
                     u.ToLowerInvariant().Contains(s)));
            }

            if (!string.IsNullOrWhiteSpace(FilterRank) &&
                Enum.TryParse<RankKey>(FilterRank, out var rank))
                q = q.Where(c => c.RankKey == rank);

            q = SortBy switch
            {
                "rank" => SortAsc ? q.OrderBy(c => c.RankKey) : q.OrderByDescending(c => c.RankKey),
                "player" => SortAsc ? q.OrderBy(c => PlayerName(c)) : q.OrderByDescending(c => PlayerName(c)),
                _ => SortAsc ? q.OrderBy(c => c.Name) : q.OrderByDescending(c => c.Name),
            };

            return q.ToList();
        }
    }

    public string PlayerName(Character c)
        => c.UserId.HasValue && UserNames.TryGetValue(c.UserId.Value, out var u) ? u : "—";

    public void SetSort(string col)
    {
        if (SortBy == col) SortAsc = !SortAsc;
        else { SortBy = col; SortAsc = true; }
        Notify();
    }

    public string SortIcon(string col)
        => SortBy != col ? " ⇅" : SortAsc ? " ↑" : " ↓";

    public void ResetFilters() { Search = ""; FilterRank = ""; Notify(); }

    // ── Modale modération ─────────────────────────────────────────────────────

    public Character? EditTarget { get; private set; }
    public bool ShowEditModal { get; private set; }

    // Rang
    public RankKey FormRank { get; set; }

    // Points de compétence
    public int FormSkillPoints { get; set; }

    /// <summary>Avoirs de compagnie saisis.</summary>
    public int FormCredits { get; set; }

    /// <summary>Points dépensés par la fiche ouverte, avec le rang et les certifications en cours de saisie.</summary>
    public int SpentPoints => EditTarget is null
        ? 0
        : new CharacterSkills(
            new Character
            {
                RankKey = FormRank,
                EquippedAbilities = EditTarget.EquippedAbilities,
                Certifications = FormCertifications,
            },
            _jobs.Find(job => job.Id == EditTarget.JobId)?.PrimaryWeaponId).SpentPoints;

    private List<JobData> _jobs = [];

    // Certifications
    public List<Certification> FormCertifications { get; private set; } = [];

    /// <summary>Certification en cours de saisie.</summary>
    public CertificationDraft Certification { get; private set; } = new();

    /// <summary>Traits ou armes que peut donner la certification en cours de saisie.</summary>
    public IReadOnlyList<CertificationTarget> CertificationTargets => Certification.Kind switch
    {
        CertificationKind.Knowledge => _topics,
        CertificationKind.Weapon => _weapons,
        _ => _origins,
    };

    /// <summary>Identifiant choisi dans cette liste, ou vide.</summary>
    public string CertificationTargetId
    {
        get => (Certification.Kind switch
        {
            CertificationKind.Knowledge => Certification.Topic,
            CertificationKind.Weapon => Certification.Weapon,
            _ => Certification.Origin,
        })?.Id ?? string.Empty;
        set
        {
            var target = CertificationTargets.FirstOrDefault(candidate => candidate.Id == value);
            switch (Certification.Kind)
            {
                case CertificationKind.Knowledge: Certification.Topic = target; break;
                case CertificationKind.Weapon: Certification.Weapon = target; break;
                default: Certification.Origin = target; break;
            }
        }
    }

    private IReadOnlyList<CertificationTarget> _origins = [];
    private IReadOnlyList<CertificationTarget> _topics = [];
    private IReadOnlyList<CertificationTarget> _weapons = [];

    public bool IsSaving { get; private set; }

    public void OpenEdit(Character c)
    {
        EditTarget = c;
        FormRank = c.RankKey;
        FormSkillPoints = c.SkillPoints;
        FormCredits = c.Credits;
        FormCertifications = c.Certifications.Select(x => new Certification
        {
            Name = x.Name,
            LinkedAbilityId = x.LinkedAbilityId,
            LinkedOriginTraitId = x.LinkedOriginTraitId,
            FreePoints = x.FreePoints,
        }).ToList();
        Certification = new CertificationDraft();
        ShowEditModal = true;
        ClearMessages();
        Notify();
    }

    public void CloseEdit() { ShowEditModal = false; EditTarget = null; Notify(); }

    public void AddCertification()
    {
        if (!Certification.CanAdd) return;
        FormCertifications.Add(Certification.Create());
        Certification = new CertificationDraft();
        Notify();
    }

    public void RemoveCertification(Certification cert)
    {
        FormCertifications.Remove(cert);
        Notify();
    }

    public async Task SaveEditAsync()
    {
        if (EditTarget is null) return;

        IsSaving = true; Notify();
        try
        {
            // Appliquer les modifications sur une copie
            var updated = EditTarget;
            updated.RankKey = FormRank;
            updated.SkillPoints = FormSkillPoints;
            updated.Credits = FormCredits;
            updated.Certifications = FormCertifications;

            var (_, error) = await api.PutAsync<object>(
                $"/api/characters/{updated.Id}", updated);

            if (error is not null) SetError(error);
            else
            {
                SetSuccess($"Fiche « {updated.Name} » mise à jour.");
                CloseEdit();
                await LoadAsync();
            }
        }
        finally { IsSaving = false; Notify(); }
    }

    // ── Suppression ───────────────────────────────────────────────────────────

    public async Task DeleteAsync(Character c)
    {
        ClearMessages();
        var error = await api.DeleteAsync($"/api/characters/{c.Id}");
        if (error is not null) SetError(error);
        else
        {
            SetSuccess($"Fiche « {c.Name} » supprimée.");
            await LoadAsync();
        }
    }

    // ── Chargement ────────────────────────────────────────────────────────────

    public async Task LoadAsync()
    {
        IsLoading = true; Notify();
        try
        {
            var characters = await api.GetAsync<List<Character>>("/api/characters") ?? [];
            var users = await api.GetAsync<List<UserDto>>("/api/users") ?? [];

            var traits = await api.GetAsync<List<TraitData>>("/api/traits") ?? [];
            var abilities = await api.GetAsync<List<AbilityData>>("/api/abilities") ?? [];

            Characters = characters;
            _jobs = await api.GetAsync<List<JobData>>("/api/jobs") ?? [];
            _origins = TraitTargets(traits, nameof(TraitCategory.Origine));
            _topics = TraitTargets(traits, nameof(TraitCategory.Connaissance));
            _weapons = abilities
                .Where(ability => ability.Category == nameof(AbilityCategory.Weapon))
                .Select(ability => new CertificationTarget(ability.Id, ability.Name))
                .ToList();
            UserNames = users.ToDictionary(u => u.Id, u => u.Username);
        }
        finally { IsLoading = false; Notify(); }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>Donne le nom d'un trait ou d'une compétence des certifications.</summary>
    /// <param name="id">Identifiant enregistré, ou null.</param>
    /// <returns>Le nom, l'identifiant s'il est inconnu des règles, ou un tiret.</returns>
    public string TargetName(string? id)
        => id is null
            ? "—"
            : _origins.Concat(_topics).Concat(_weapons).FirstOrDefault(target => target.Id == id)?.Name ?? id;

    private static List<CertificationTarget> TraitTargets(IEnumerable<TraitData> traits, string category)
        => traits
            .Where(trait => trait.Category == category)
            .Select(trait => new CertificationTarget(trait.Id, trait.Name))
            .ToList();

    private void SetError(string msg) { Error = msg; Success = null; Notify(); }
    private void SetSuccess(string msg) { Success = msg; Error = null; Notify(); }
    private void ClearMessages() { Error = null; Success = null; }
    private void Notify() => OnStateChanged?.Invoke();
}
