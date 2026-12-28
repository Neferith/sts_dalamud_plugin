using Microsoft.AspNetCore.Components.Forms;
using Sts.Domain;
using Sts.Domain.Character;
using Sts.Domain.Repository;
using STS.Web.Services;

namespace STS.Web.ViewModels;

/// <summary>
/// ViewModel de la page d'édition d'une fiche personnage.
/// Travaille sur une copie locale du personnage et persiste via PUT après chaque mutation.
/// </summary>
public sealed class CharacterEditViewModel(
    CharacterApiService api,
    AuthService auth,
    TraitRepository traits,
    JobRepository jobs,
    AbilityRepository abilities)
{
    // ── État ──────────────────────────────────────────────────────────────────

    public Character?  Character { get; private set; }
    public bool        IsLoading { get; private set; }
    public bool        IsSaving  { get; private set; }
    public string?     Error     { get; private set; }
    public string?     Success   { get; private set; }

    /// <summary>Indique qu'un upload d'image est en cours.</summary>
    public bool IsUploadingImage { get; private set; }

    public bool IsOwner =>
        auth.IsAuthenticated &&
        Character is not null &&
        Character.UserId == auth.UserId;

    public Action? OnStateChanged { get; set; }

    // ── Champs du formulaire principal ────────────────────────────────────────

    public string  FormName        { get; set; } = string.Empty;
    public string  FormHistoire    { get; set; } = string.Empty;
    public int     FormSkillPoints { get; set; }
    public int     FormCredits     { get; set; }

    /// <summary>URL absolue de l'image du personnage, ou null si aucune image.</summary>
    public string? ImageUrl => Character?.ImageUrl is null ? null
        : api.AbsoluteImageUrl(Character.ImageUrl);

    // ── Formulaire certification ──────────────────────────────────────────────

    public bool   ShowCertModal      { get; private set; }

    /// <summary>Certification en cours de saisie.</summary>
    public CertificationDraft NewCertification { get; private set; } = new();

    // ── Formulaire inventaire ─────────────────────────────────────────────────

    public bool         ShowItemModal    { get; private set; }
    public string       NewItemName      { get; set; } = string.Empty;
    public string       NewItemDesc      { get; set; } = string.Empty;
    public ItemCategory NewItemCategory  { get; set; } = ItemCategory.Item;

    /// <summary>Indique qu'on compte les exemplaires du nouvel objet.</summary>
    public bool         NewItemIsCounted { get; set; }

    /// <summary>Nombre d'exemplaires du nouvel objet.</summary>
    public int          NewItemCount     { get; set; } = 1;
    public string       NewItemAbilityId { get; set; } = string.Empty;

    // ── Données de référence ──────────────────────────────────────────────────

    public IReadOnlyList<Job>   AllJobs    => jobs.GetAll();
    public IReadOnlyList<Trait> AllTraits  => traits.GetAll();

    /// <summary>Sujets de connaissance, dans l'ordre des règles.</summary>
    public IReadOnlyList<Trait> KnowledgeTraits
        => traits.GetByCategory(TraitCategory.Connaissance);

    /// <summary>Passifs de la fiche, sans les connaissances.</summary>
    public IReadOnlyList<string> Passives => Character?.GetPassives(traits) ?? [];

    public IReadOnlyList<Trait> OriginTraits
        => traits.GetByCategory(TraitCategory.Origine);

    public IReadOnlyList<Trait> AvailableTraits(TraitCategory category)
    {
        if (Character is null) return [];
        return [.. traits.GetByCategory(category)
            .Where(t => !Character.HasTrait(t.Id))
            .Where(t => !t.IsReservedToOthers(Character.JobId))];
    }

    public IReadOnlyList<Ability> AvailableAbilities(AbilityCategory category)
    {
        if (Character is null) return [];
        return [.. abilities.GetByCategory(category)
            .Where(a => Character.GetAbilityLevel(a.Id) == 0)
            .Where(a => !a.IsReservedToOthers(Character.JobId))];
    }

    public IReadOnlyList<Ability> WeaponAbilities => abilities.GetWeapons();

    public string JobName(string? jobId)
        => jobId is null ? "— Aucun —" : jobs.GetById(jobId)?.Name ?? jobId;

    public Trait?   GetTrait(string id)   => traits.GetById(id);
    public Ability? GetAbility(string id) => abilities.GetById(id);

    public string AbilityName(string id)  => abilities.GetById(id)?.Name ?? id;
    public string TraitName(string id)    => traits.GetById(id)?.Name ?? id;

    /// <summary>Points et armes de la fiche, avec les points enregistrés.</summary>
    public CharacterSkills Skills => CharacterSkills.For(Character ?? new Character(), jobs);

    /// <summary>Points restants avec la valeur saisie, pas encore enregistrée.</summary>
    public int RemainingFormPoints => Math.Max(0, FormSkillPoints - Skills.SpentPoints);

    /// <summary>Explique pourquoi un trait ne peut pas être équipé, avec les règles du plugin.</summary>
    /// <param name="trait">Trait proposé.</param>
    /// <returns>La raison, ou null s'il peut l'être.</returns>
    public string? TraitProblem(Trait trait)
        => Character is null ? null : EquipTraitRules.FindProblem(Character, trait, traits);

    public static string CategoryLabel(TraitCategory c) => c switch
    {
        TraitCategory.RoleDps      => "Rôle — DPS",
        TraitCategory.RoleSoigneur => "Rôle — Soigneur",
        TraitCategory.RoleTank     => "Rôle — Tank",
        TraitCategory.Job          => "Job",
        _                          => c.ToString(),
    };

    public static string AbilityCategoryLabel(AbilityCategory c) => c switch
    {
        AbilityCategory.Weapon       => "Armes",
        AbilityCategory.RoleDps      => "Rôle — DPS",
        AbilityCategory.RoleSoigneur => "Rôle — Soigneur",
        AbilityCategory.RoleTank     => "Rôle — Tank",
        AbilityCategory.Job          => "Job",
        _                            => c.ToString(),
    };

    // ── Chargement ────────────────────────────────────────────────────────────

    public async Task LoadAsync(Guid id)
    {
        IsLoading = true; Notify();
        try
        {
            Character = await api.GetByIdAsync(id);
            if (Character is null) { Error = "Personnage introuvable."; return; }
            FormName        = Character.Name;
            FormHistoire    = Character.Histoire;
            FormSkillPoints = Character.SkillPoints;
            FormCredits     = Character.Credits;
        }
        catch (Exception ex) { Error = $"Erreur : {ex.Message}"; }
        finally { IsLoading = false; Notify(); }
    }

    // ── Sauvegarde principale (nom, histoire, points) ─────────────────────────

    public async Task SaveBasicInfoAsync()
    {
        if (Character is null) return;
        if (string.IsNullOrWhiteSpace(FormName)) { SetError("Le nom est requis."); return; }

        Character.Name        = FormName.Trim();
        Character.Histoire    = FormHistoire;
        Character.SkillPoints = Math.Max(0, FormSkillPoints);
        Character.Credits     = FormCredits;
        FormCredits           = Character.Credits;

        await PersistAsync("Informations sauvegardées.");
    }

    // ── Rang ──────────────────────────────────────────────────────────────────

    public async Task SetRankAsync(RankKey rank)
    {
        if (Character is null) return;
        Character.RankKey = rank;
        await PersistAsync();
    }

    // ── Race ──────────────────────────────────────────────────────────────────

    public async Task SetRaceAsync(CharacterRace race)
    {
        if (Character is null) return;
        Character.Race = race;
        await PersistAsync();
    }

    // ── Réputation ────────────────────────────────────────────────────────────

    public async Task ChangeReputationAsync(int delta)
    {
        if (Character is null) return;
        Character.ReputationLevel = Reputation.Clamp(Character.ReputationLevel + delta);
        await PersistAsync();
    }

    // ── Job ───────────────────────────────────────────────────────────────────

    public async Task SetJobAsync(string? jobId)
    {
        if (Character is null) return;
        Character.JobId = jobId;
        await PersistAsync();
    }

    // ── Image ─────────────────────────────────────────────────────────────────────

    /// <summary>Déclenché quand l'utilisateur sélectionne un fichier image.</summary>
    public async Task OnImageSelectedAsync(IBrowserFile file)
    {
        if (Character is null) return;

        const long maxSize = 5 * 1024 * 1024;
        if (file.Size > maxSize) { SetError("Le fichier ne doit pas dépasser 5 Mo."); return; }

        // Bufferiser les bytes AVANT tout Notify() — le re-render détruirait
        // la référence JS du InputFile et rendrait OpenReadStream inutilisable.
        byte[] bytes;
        try
        {
            await using var readStream = file.OpenReadStream(maxSize);
            using var ms = new MemoryStream();
            await readStream.CopyToAsync(ms);
            bytes = ms.ToArray();
        }
        catch (Exception ex)
        {
            SetError($"Impossible de lire le fichier : {ex.Message}");
            return;
        }

        IsUploadingImage = true; ClearMessages(); Notify();
        try
        {
            using var uploadStream = new MemoryStream(bytes);
            var error = await api.UploadImageAsync(Character.Id, uploadStream, file.Name, file.ContentType);
            if (error is not null) { SetError(error); return; }

            var updated = await api.GetByIdAsync(Character.Id);
            if (updated is not null) Character.ImageUrl = updated.ImageUrl;
        }
        finally { IsUploadingImage = false; Notify(); }
    }

    // ── Trait d'origine ───────────────────────────────────────────────────────

    public async Task SetOriginTraitAsync(string? traitId)
    {
        if (Character is null) return;
        Character.OriginTraitId = traitId;
        await PersistAsync();
    }

    // ── Traits équipés ────────────────────────────────────────────────────────

    public async Task EquipTraitAsync(string traitId)
    {
        if (Character is null) return;
        if (EquipTraitRules.FindProblem(Character, traits.GetById(traitId), traits) is { } problem) { SetError(problem); return; }

        Character.EquippedTraitIds.Add(traitId);
        await PersistAsync();
    }

    public async Task UnequipTraitAsync(string traitId)
    {
        if (Character is null) return;
        Character.EquippedTraitIds.Remove(traitId);
        await PersistAsync();
    }

    // ── Compétences ───────────────────────────────────────────────────────────

    public async Task LearnAbilityAsync(string abilityId)
    {
        if (Character is null) return;
        var ability = abilities.GetById(abilityId);
        if (ability is null) return;

        if (Skills.FindProblem(ability, ability.StartLevel) is { } problem) { SetError(problem); return; }

        Character.EquippedAbilities.Add(new EquippedAbility { AbilityId = abilityId, Level = ability.StartLevel });
        await PersistAsync();
    }

    public async Task LevelUpAbilityAsync(string abilityId)
    {
        if (Character is null) return;
        var ability  = abilities.GetById(abilityId);
        var equipped = Character.EquippedAbilities.FirstOrDefault(a => a.AbilityId == abilityId);
        if (ability is null || equipped is null) return;

        if (Skills.FindProblem(ability, equipped.Level + 1) is { } problem) { SetError(problem); return; }

        equipped.Level++;
        await PersistAsync();
    }

    public async Task UnequipAbilityAsync(string abilityId)
    {
        if (Character is null) return;
        Character.EquippedAbilities.RemoveAll(a => a.AbilityId == abilityId);
        await PersistAsync();
    }

    // ── Certifications ────────────────────────────────────────────────────────

    public void OpenCertModal()
    {
        NewCertification = new CertificationDraft();
        ShowCertModal = true;
        Notify();
    }

    public void CloseCertModal() { ShowCertModal = false; Notify(); }

    public async Task AddCertificationAsync()
    {
        if (Character is null) return;
        if (!NewCertification.CanAdd) { SetError(NewCertification.MissingReason); return; }

        Character.Certifications.Add(NewCertification.Create());
        ShowCertModal = false;
        await PersistAsync("Certification ajoutée.");
    }

    public async Task RemoveCertificationAsync(string certId)
    {
        if (Character is null) return;
        Character.Certifications.RemoveAll(c => c.Id == certId);
        await PersistAsync();
    }

    // ── Inventaire ────────────────────────────────────────────────────────────

    public void OpenItemModal()
    {
        NewItemName = NewItemDesc = NewItemAbilityId = string.Empty;
        NewItemCategory = ItemCategory.Item;
        NewItemIsCounted = false;
        NewItemCount = 1;
        ShowItemModal = true;
        Notify();
    }

    public void CloseItemModal() { ShowItemModal = false; Notify(); }

    public async Task AddItemAsync()
    {
        if (Character is null) return;
        if (string.IsNullOrWhiteSpace(NewItemName)) { SetError("Le nom est requis."); return; }

        Character.Inventory.Add(new CharacterItem
        {
            Name            = NewItemName.Trim(),
            Description     = NewItemDesc.Trim(),
            Category        = NewItemCategory,
            LinkedAbilityId = string.IsNullOrEmpty(NewItemAbilityId) ? null : NewItemAbilityId,
            SortIndex       = Character.Inventory.Count,
            Quantity        = NewItemIsCounted && NewItemCategory == ItemCategory.Item
                ? Math.Clamp(NewItemCount, 1, CharacterItem.MaxQuantity)
                : null,
        });

        ShowItemModal = false;
        await PersistAsync("Objet ajouté.");
    }

    public async Task RemoveItemAsync(string itemId)
    {
        if (Character is null) return;
        if (Character.MainHandItemId == itemId) Character.MainHandItemId = null;
        if (Character.OffHandItemId  == itemId) Character.OffHandItemId  = null;
        Character.Inventory.RemoveAll(i => i.Id == itemId);
        // Réindexer
        for (var i = 0; i < Character.Inventory.Count; i++)
            Character.Inventory[i].SortIndex = i;
        await PersistAsync();
    }

    /// <summary>Ajoute ou retire des exemplaires d'un objet. 0 commence seulement à les compter.</summary>
    /// <param name="item">Objet de la fiche.</param>
    /// <param name="delta">Exemplaires ajoutés, ou retirés si le nombre est négatif.</param>
    public async Task ChangeItemQuantityAsync(CharacterItem item, int delta)
    {
        item.ChangeQuantity(delta);
        await PersistAsync();
    }

    public async Task SetItemSlotAsync(string slot, string? itemId)
    {
        if (Character is null) return;
        if (slot == "main") Character.MainHandItemId = itemId;
        else                Character.OffHandItemId  = itemId;

        foreach (var item in Character.Inventory)
            item.IsEquipped = item.Id == Character.MainHandItemId || item.Id == Character.OffHandItemId;

        await PersistAsync();
    }

    // ── Persistance ───────────────────────────────────────────────────────────

    private async Task PersistAsync(string? successMsg = null)
    {
        if (Character is null) return;
        IsSaving = true; ClearMessages(); Notify();
        try
        {
            var error = await api.UpdateAsync(Character);
            if (error is not null) SetError(error);
            else if (successMsg is not null) SetSuccess(successMsg);
        }
        finally { IsSaving = false; Notify(); }
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private void SetError(string msg)   { Error = msg;   Success = null; Notify(); }
    private void SetSuccess(string msg) { Success = msg; Error = null;   Notify(); }
    private void ClearMessages()        { Error = null;  Success = null; }
    private void Notify() => OnStateChanged?.Invoke();
}
