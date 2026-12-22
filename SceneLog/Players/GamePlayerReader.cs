using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace SceneLog.Players;

/// <summary>
/// Lecteur Dalamud des joueurs autour et des membres de l'équipe. À appeler SUR LE FIL
/// DU JEU, au clic seulement (ouverture de la liste, bouton Actualiser) — jamais à
/// chaque image. Copie noms, mondes et distances dans des <see cref="PlayerCandidate"/>
/// purs : aucune référence aux objets du jeu n'est conservée. Joueurs uniquement
/// (IPlayerCharacter exclut PNJ, montures et familiaris), jamais soi-même.
/// </summary>
public sealed class GamePlayerReader
{
    private readonly IObjectTable _objectTable;
    private readonly IPartyList _partyList;
    private readonly IPluginLog _log;

    /// <summary>Initialise le lecteur.</summary>
    public GamePlayerReader(IObjectTable objectTable, IPartyList partyList, IPluginLog log)
    {
        _objectTable = objectTable;
        _partyList = partyList;
        _log = log;
    }

    /// <summary>
    /// Joueurs autour du joueur local, avec leur monde d'origine et leur distance.
    /// Vide si introuvable, jamais d'exception.
    /// </summary>
    public IReadOnlyList<PlayerCandidate> ReadNearbyPlayers()
    {
        try
        {
            var local = _objectTable.LocalPlayer;
            var localPosition = local?.Position;
            var result = new List<PlayerCandidate>();

            foreach (var obj in _objectTable)
            {
                // Joueurs uniquement : IPlayerCharacter exclut PNJ, montures, familiaris.
                if (obj is not IPlayerCharacter pc)
                    continue;
                if (local is not null && pc.EntityId == local.EntityId)
                    continue;

                var name = pc.Name.TextValue;
                if (name.Length == 0)
                    continue;

                var world = pc.HomeWorld.ValueNullable?.Name.ExtractText();
                float? distance = localPosition is null
                    ? null
                    : Vector3.Distance(localPosition.Value, pc.Position);

                result.Add(new PlayerCandidate(name, world, distance));
            }

            return result;
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "[SceneLog] Personnages autour illisibles.");
            return [];
        }
    }

    /// <summary>
    /// Membres de l'équipe (ou de l'alliance), avec leur monde. Vide si introuvable,
    /// jamais d'exception.
    /// </summary>
    public IReadOnlyList<PlayerCandidate> ReadPartyMembers()
    {
        try
        {
            var localEntityId = _objectTable.LocalPlayer?.EntityId;
            var result = new List<PlayerCandidate>();

            foreach (var member in _partyList)
            {
                if (localEntityId is not null && member.EntityId == localEntityId.Value)
                    continue;

                var name = member.Name.TextValue;
                if (name.Length == 0)
                    continue;

                var world = member.World.ValueNullable?.Name.ExtractText();
                result.Add(new PlayerCandidate(name, world, null));
            }

            return result;
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "[SceneLog] Membres de l'équipe illisibles.");
            return [];
        }
    }
}
