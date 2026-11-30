using System.Collections.Generic;
using Fusion;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class FusionSession
    {
        sealed class MountedPlayer
        {
            public MobActor Horse;
            public int InputSequence;
        }

        readonly Dictionary<PlayerRef, MountedPlayer> mountedPlayers =
            new Dictionary<PlayerRef, MountedPlayer>();
        readonly Dictionary<PlayerRef, float> personalHorseCallTimes =
            new Dictionary<PlayerRef, float>();
        MobActor personalHorseReplica;
        internal bool CanCallPersonalHorse => Connected && synchronized;
        internal MobActor LocalPersonalHorse =>
            !Connected ? null
            : Runner.IsSharedModeMasterClient ? game.Spawner.FindPersonalHorse(Runner.LocalPlayer)
            : personalHorseReplica && personalHorseReplica.Health > 0 ? personalHorseReplica
            : null;

        internal bool TryHorseOwnerPosition(PlayerRef owner, out Vector3 position)
        {
            if (owner == Runner.LocalPlayer)
            {
                position = game.Player.transform.position;
                return true;
            }
            if (poses.TryGetValue(owner, out var pose))
            {
                position = pose.position;
                return WorldBounds.Fits(position)
                    && position.y >= 0
                    && position.y < game.World.Content.Settings.worldHeight;
            }
            position = default;
            return false;
        }

        internal void RequestPersonalHorse()
        {
            if (!CanCallPersonalHorse)
                return;
            if (Runner.IsSharedModeMasterClient)
                CallPersonalHorse(Runner.LocalPlayer);
            else
                Send(Runner.GetMasterClient(), new SessionPacket { kind = "horse_call" });
        }

        void CallPersonalHorse(PlayerRef owner)
        {
            float now = Time.unscaledTime;
            if (
                OwnedMount(owner)
                || personalHorseCallTimes.TryGetValue(owner, out var next) && now < next
                || !TryHorseOwnerPosition(owner, out var position)
            )
                return;
            personalHorseCallTimes[owner] = now + 2.7f;
            if (game.Spawner.CallPersonalHorse(owner, position))
                return;
            const string message = "Рядом нет места для лошади";
            if (owner == Runner.LocalPlayer)
                game.Player.Notify(message);
            else
                Send(owner, new SessionPacket { kind = "notice", name = message });
        }

        void RemovePersonalHorse(PlayerRef owner)
        {
            personalHorseCallTimes.Remove(owner);
            if (game && Runner && Runner.IsSharedModeMasterClient)
                game.Spawner.RemovePersonalHorse(owner);
        }

        float mountReplyUntil,
            nextMountInput;
        int mountRequestSequence,
            mountInputSequence;
        bool mountJumpQueued;

        MobActor OwnedMount(PlayerRef owner)
        {
            if (!mountedPlayers.TryGetValue(owner, out var entry))
                return null;
            if (entry.Horse && entry.Horse.Mounted && entry.Horse.Rider == owner)
                return entry.Horse;
            mountedPlayers.Remove(owner);
            return null;
        }

        internal void RequestMount(MobActor horse)
        {
            if (
                !Connected
                || !synchronized
                || !horse
                || game.Player.SittingPose
                || Time.unscaledTime < mountReplyUntil
            )
                return;
            if (Runner.IsSharedModeMasterClient)
            {
                GrantMount(Runner.LocalPlayer, horse, 0);
                return;
            }
            if (horse.NetworkId <= 0)
                return;
            mountReplyUntil = Time.unscaledTime + 2;
            Send(
                Runner.GetMasterClient(),
                new SessionPacket
                {
                    kind = "mount_request",
                    count = horse.NetworkId,
                    swing = ++mountRequestSequence,
                }
            );
        }

        void GrantMount(PlayerRef owner, MobActor horse, int request)
        {
            bool ok =
                horse
                && !OwnedMount(owner)
                && !seats.ContainsKey(owner)
                && TryCombatPose(owner, out var position, out _)
                && horse.TryMount(position, owner);
            if (ok)
                mountedPlayers.Add(owner, new MountedPlayer { Horse = horse });
            if (owner == Runner.LocalPlayer)
            {
                if (!ok)
                    game.Player.Notify(GameText.Get("Не удалось сесть на лошадь"));
                else if (!game.Player.StartRiding(horse))
                    ReleaseMount(owner);
                return;
            }
            Send(
                owner,
                new SessionPacket
                {
                    kind = "mount_result",
                    count = ok ? horse.NetworkId : 0,
                    swing = request,
                }
            );
        }

        internal void DriveMount(Vector3 direction, bool jump)
        {
            if (!Connected)
                return;
            if (Runner.IsSharedModeMasterClient)
            {
                var horse = OwnedMount(Runner.LocalPlayer);
                if (horse)
                    horse.RideInput(direction, jump);
                return;
            }
            mountJumpQueued |= jump;
            if (Time.unscaledTime < nextMountInput)
                return;
            var mount = game.Player.RidingHorse;
            if (!mount)
                return;
            nextMountInput = Time.unscaledTime + .10f;
            Send(
                Runner.GetMasterClient(),
                new SessionPacket
                {
                    kind = "mount_input",
                    count = mount.NetworkId,
                    velocity = direction,
                    seated = mountJumpQueued,
                    swing = ++mountInputSequence,
                }
            );
            mountJumpQueued = false;
        }

        internal void LeaveMount()
        {
            mountJumpQueued = false;
            if (!Connected)
                return;
            if (Runner.IsSharedModeMasterClient)
                ReleaseMount(Runner.LocalPlayer);
            else
                Send(
                    Runner.GetMasterClient(),
                    new SessionPacket { kind = "mount_leave", swing = ++mountRequestSequence }
                );
        }

        void ReleaseMount(PlayerRef owner, int id = 0)
        {
            var horse = OwnedMount(owner);
            if (!horse || (id != 0 && horse.NetworkId != id))
                return;
            mountedPlayers.Remove(owner);
            horse.ReleaseRider();
        }

        void ResetMounts()
        {
            foreach (var entry in mountedPlayers.Values)
                if (entry.Horse)
                    entry.Horse.ReleaseRider();
            mountedPlayers.Clear();
            personalHorseCallTimes.Clear();
            mountReplyUntil = 0;
            mountJumpQueued = false;
            game.Player.Dismount(false);
        }

        MobActor PeerMount(PlayerRef owner, int id)
        {
            if (id <= 0)
                return null;
            if (Runner.IsSharedModeMasterClient)
            {
                var horse = OwnedMount(owner);
                return horse && horse.NetworkId == id ? horse : null;
            }
            return remoteMobs.TryGetValue(id, out var replica) && replica && replica.Rider == owner
                ? replica
                : null;
        }

        void ApplyMountPacket(PlayerRef player, SessionPacket packet)
        {
            if (packet.kind == "mount_result" && player == Runner.GetMasterClient())
            {
                bool pending =
                    packet.swing == mountRequestSequence && Time.unscaledTime <= mountReplyUntil;
                if (pending)
                    mountReplyUntil = 0;
                if (packet.count == 0)
                {
                    if (pending)
                        game.Player.Notify(GameText.Get("Не удалось сесть на лошадь"));
                }
                else if (
                    !pending
                    || !remoteMobs.TryGetValue(packet.count, out var horse)
                    || !game.Player.StartRiding(horse)
                )
                    Send(
                        Runner.GetMasterClient(),
                        new SessionPacket { kind = "mount_leave", count = packet.count }
                    );
                return;
            }
            if (!Runner.IsSharedModeMasterClient || !synchronized)
                return;
            if (packet.kind == "mount_leave")
                ReleaseMount(player, packet.count);
            else if (packet.kind == "mount_input")
            {
                var horse = OwnedMount(player);
                if (!horse || horse.NetworkId != packet.count)
                    return;
                var entry = mountedPlayers[player];
                if (packet.swing <= entry.InputSequence)
                    return;
                entry.InputSequence = packet.swing;
                horse.RideInput(packet.velocity, packet.seated);
            }
            else if (packet.kind == "mount_request" && packet.count > 0)
            {
                MobActor horse = null;
                foreach (var actor in game.GetComponentsInChildren<MobActor>())
                    if (actor.NetworkId == packet.count && actor.Definition.IsMount)
                    {
                        horse = actor;
                        break;
                    }
                GrantMount(player, horse, packet.swing);
            }
        }
    }
}
