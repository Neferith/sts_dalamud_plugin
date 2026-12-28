using System;
using System.Collections.Generic;
using System.Linq;
using Sts.Domain;
using Sts.Domain.Character;

namespace STSPlugin.Presentation;

/// <summary>Brouillon de l'onglet Aperçu : rien n'est écrit dans la fiche avant l'enregistrement.</summary>
public sealed class CharacterDraft
{
    private readonly Field<string> _name = new(c => c.Name, (c, value) => c.Name = value, value => value.Trim());
    private readonly Field<string> _histoire = new(c => c.Histoire, (c, value) => c.Histoire = value);
    private readonly Field<CharacterRace> _race = new(c => c.Race, (c, value) => c.Race = value);
    private readonly Field<string?> _jobId = new(c => c.JobId, (c, value) => c.JobId = value);
    private readonly Field<RankKey> _rankKey = new(c => c.RankKey, (c, value) => c.RankKey = value);
    private readonly Field<int> _reputationLevel = new(c => c.ReputationLevel, (c, value) => c.ReputationLevel = value);
    private readonly Field<int> _skillPoints = new(c => c.SkillPoints, (c, value) => c.SkillPoints = value);
    private readonly Field<int> _credits = new(c => c.Credits, (c, value) => c.Credits = value);
    private readonly IReadOnlyList<IField> _fields;

    /// <summary>Crée un brouillon identique à la fiche.</summary>
    /// <param name="character">Fiche affichée.</param>
    public CharacterDraft(Character character)
    {
        _fields = [_name, _histoire, _race, _jobId, _rankKey, _reputationLevel, _skillPoints, _credits];
        foreach (var field in _fields)
            field.Load(character);
    }

    /// <summary>Nom.</summary>
    public string Name { get => _name.Value; set => _name.Value = value; }

    /// <summary>Histoire.</summary>
    public string Histoire { get => _histoire.Value; set => _histoire.Value = value; }

    /// <summary>Race.</summary>
    public CharacterRace Race { get => _race.Value; set => _race.Value = value; }

    /// <summary>Job, ou null.</summary>
    public string? JobId { get => _jobId.Value; set => _jobId.Value = value; }

    /// <summary>Rang.</summary>
    public RankKey RankKey { get => _rankKey.Value; set => _rankKey.Value = value; }

    /// <summary>Niveau de réputation.</summary>
    public int ReputationLevel { get => _reputationLevel.Value; set => _reputationLevel.Value = value; }

    /// <summary>Points accordés par le MJ.</summary>
    public int SkillPoints { get => _skillPoints.Value; set => _skillPoints.Value = value; }

    /// <summary>Avoirs de compagnie.</summary>
    public int Credits { get => _credits.Value; set => _credits.Value = value; }

    /// <summary>Indique qu'au moins un champ diffère de la fiche.</summary>
    public bool IsModified => _fields.Any(item => item.IsModified);

    /// <summary>Indique que le brouillon peut être enregistré.</summary>
    public bool CanSave => !string.IsNullOrWhiteSpace(Name);

    /// <summary>Reprend la fiche à jour, sans toucher aux champs modifiés par le joueur.</summary>
    /// <param name="character">Fiche affichée.</param>
    public void Refresh(Character character)
    {
        foreach (var field in _fields)
            field.Refresh(character);
    }

    /// <summary>Abandonne les modifications.</summary>
    public void Reset()
    {
        foreach (var field in _fields)
            field.Reset();
    }

    /// <summary>Fige les modifications actuelles pour les appliquer plus tard, sur un autre fil.</summary>
    /// <returns>L'action qui écrit seulement les champs modifiés dans une fiche.</returns>
    public Action<Character> CreatePatch()
    {
        var writes = _fields.Where(field => field.IsModified).Select(field => field.CreateWrite()).ToList();
        return character =>
        {
            foreach (var write in writes)
                write(character);
        };
    }

    private interface IField
    {
        bool IsModified { get; }

        void Load(Character character);

        void Refresh(Character character);

        void Reset();

        Action<Character> CreateWrite();
    }

    /// <summary>Valeur saisie et valeur de la fiche.</summary>
    private sealed class Field<T>(Func<Character, T> read, Action<Character, T> write, Func<T, T>? normalize = null)
        : IField
    {
        private T _saved = default!;

        public T Value { get; set; } = default!;

        public bool IsModified => !EqualityComparer<T>.Default.Equals(Normalized, _saved);

        private T Normalized => normalize is null ? Value : normalize(Value);

        public void Load(Character character)
        {
            _saved = read(character);
            Value = _saved;
        }

        public void Refresh(Character character)
        {
            var current = read(character);
            if (EqualityComparer<T>.Default.Equals(current, _saved))
                return;

            if (!IsModified)
                Value = current;
            _saved = current;
        }

        public void Reset() => Value = _saved;

        public Action<Character> CreateWrite()
        {
            var value = Normalized;
            return character => write(character, value);
        }
    }
}
