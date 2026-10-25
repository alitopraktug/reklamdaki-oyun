using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace RO
{
    /// iOS App Tracking Transparency (Assets/Plugins/iOS/RoAtt.mm). Yalnızca kullanıcı izin ekranında
    /// kişiselleştirilmiş reklamı seçerse sorulur. Android'de ve editörde gerekmez.
    public static class AttBridge
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int _RO_ATT_Status();
        [DllImport("__Internal")] static extern void _RO_ATT_Request(string gameObject, string method);
#endif
        static Action<Att> pending;

        // iOS: 0 sorulmadı, 1 kısıtlı, 2 reddedildi, 3 izin verildi
        public static Att FromIos(int s) => s == 0 ? Att.NotDetermined : s == 3 ? Att.Authorized : Att.Denied;

        public static Att Status
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return FromIos(_RO_ATT_Status());
#else
                return Att.NotNeeded;
#endif
            }
        }

        /// Sistem sorusunu gösterir; cevap Monetize.OnAttResult üzerinden gelir.
        public static void Request(Action<Att> done)
        {
#if UNITY_IOS && !UNITY_EDITOR
            pending = done;
            _RO_ATT_Request(Monetize.I.gameObject.name, nameof(Monetize.OnAttResult));
#else
            done(Status);
#endif
        }

        public static void Answer(string status)
        {
            var d = pending;
            pending = null;
            d?.Invoke(int.TryParse(status, out var s) ? FromIos(s) : Att.Denied);
        }
    }
}
