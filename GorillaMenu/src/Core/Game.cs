// EVERY touch point with Gorilla Tag and Photon is in this file, by reflection.
// If a game update renames something, this is the only file that should need editing.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace GorillaMenu
{
    public static class Game
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static readonly Dictionary<string, Type> types = new Dictionary<string, Type>();
        static readonly HashSet<string> warned = new HashSet<string>();
        public static Action<string> Log = _ => { };

        public static void Warn(string what)
        {
            if (warned.Add(what)) Log("Not found (game update?): " + what);
        }

        public static Type FindType(string name)
        {
            if (types.TryGetValue(name, out var t)) return t;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                if ((t = a.GetType(name, false)) != null) { types[name] = t; return t; }
            return null;   // not cached: the assembly may load later
        }

        public static object Get(object target, string name, Type type = null)
        {
            type = type ?? target?.GetType();
            for (; type != null; type = type.BaseType)
            {
                var f = type.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f.IsStatic || target != null ? f.GetValue(target) : null;
                var p = type.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0 && p.CanRead)
                    return p.GetGetMethod(true).IsStatic || target != null ? p.GetValue(target) : null;
            }
            return null;
        }

        public static bool Set(object target, string name, object value)
        {
            for (var type = target?.GetType(); type != null; type = type.BaseType)
            {
                var f = type.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) { f.SetValue(target, value); return true; }
                var p = type.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.CanWrite) { p.SetValue(target, value); return true; }
            }
            Warn(name);
            return false;
        }

        static object Singleton(string typeName)
        {
            var t = FindType(typeName);
            if (t == null) return null;
            return Get(null, "Instance", t) ?? Get(null, "_instance", t);
        }

        // ---- Room ----
        public static bool ReadRoom(out bool inRoom, out bool? visible, out string mode)
        {
            inRoom = false; visible = null; mode = null;
            var photon = FindType("Photon.Pun.PhotonNetwork");
            if (photon == null) { Warn("PhotonNetwork"); return false; }
            inRoom = Get(null, "InRoom", photon) as bool? ?? false;
            var room = inRoom ? Get(null, "CurrentRoom", photon) : null;
            if (room == null) return true;
            visible = Get(room, "IsVisible") as bool?;
            var props = Get(room, "CustomProperties") as System.Collections.IDictionary;
            mode = props?["gameMode"]?.ToString();
            return true;
        }

        // ---- Local player ----
        public static Component Player
        {
            get
            {
                var c = Singleton("GorillaLocomotion.GTPlayer") as Component;
                if (c == null) Warn("GTPlayer.Instance");
                return c;
            }
        }

        public static Rigidbody Body { get { var p = Player; return p == null ? null : p.GetComponent<Rigidbody>(); } }

        public static void SetVelocity(Rigidbody body, Vector3 v)
        {
            // Unity 6 renamed velocity to linearVelocity.
            if (body == null) return;
            var p = typeof(Rigidbody).GetProperty("linearVelocity") ?? typeof(Rigidbody).GetProperty("velocity");
            p?.SetValue(body, v);
        }

        public static void Teleport(Vector3 position)
        {
            var player = Player;
            if (player == null) return;
            foreach (var m in player.GetType().GetMethods(Any))
            {
                if (m.Name != "TeleportTo") continue;
                var ps = m.GetParameters();
                if (ps.Length < 2 || ps[0].ParameterType != typeof(Vector3) || ps[1].ParameterType != typeof(Quaternion)) continue;
                var args = new object[ps.Length];
                args[0] = position; args[1] = player.transform.rotation;
                for (int i = 2; i < ps.Length; i++)
                    args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue :
                              ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
                m.Invoke(player, args);
                SetVelocity(Body, Vector3.zero);
                return;
            }
            Warn("GTPlayer.TeleportTo");
        }

        // ---- Join by code (the same call the in-game computer makes) ----
        public static string Status = "";
        public static void Join(string code)
        {
            var target = Singleton("GorillaNetworking.PhotonNetworkController");
            if (target != null)
                foreach (var m in target.GetType().GetMethods(Any))
                {
                    var ps = m.GetParameters();
                    if (m.Name != "AttemptToJoinSpecificRoom" || ps.Length < 1 || ps[0].ParameterType != typeof(string)) continue;
                    var args = new object[ps.Length];
                    args[0] = code;
                    for (int i = 1; i < ps.Length; i++)
                        args[i] = ps[i].HasDefaultValue ? ps[i].DefaultValue :
                                  ps[i].ParameterType.IsValueType ? Activator.CreateInstance(ps[i].ParameterType) : null;
                    m.Invoke(target, args);
                    Status = "Joining " + code;
                    return;
                }
            Warn("AttemptToJoinSpecificRoom");
            Status = "Join failed: use the in-game computer";
        }

        // ---- Rigs ----
        public static Component LocalRig => Get(Singleton("GorillaTagger"), "offlineVRRig") as Component;

        public static List<Component> RemoteRigs()
        {
            var list = new List<Component>();
            var type = FindType("VRRig");
            if (type == null) { Warn("VRRig"); return list; }
            var local = LocalRig;
            foreach (var o in UnityEngine.Object.FindObjectsOfType(type))
            {
                var rig = o as Component;
                if (rig == null || rig == local || !rig.gameObject.activeInHierarchy) continue;
                if (Get(rig, "isOfflineVRRig") as bool? == true || Get(rig, "isLocal") as bool? == true) continue;
                list.Add(rig);
            }
            return list;
        }

        public static string RigName(Component rig)
        {
            var creator = Get(rig, "Creator") ?? Get(rig, "creator");
            var name = Get(rig, "playerNameVisible") as string ?? Get(creator, "NickName") as string;
            return string.IsNullOrEmpty(name) ? "Gorilla" : name;
        }
    }
}
