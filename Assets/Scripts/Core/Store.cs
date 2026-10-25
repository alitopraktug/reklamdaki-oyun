using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Purchasing;

namespace RO
{
    /// Uygulama içi satın alma. Telefonda Unity IAP, editörde sahte mağaza.
    public interface IStoreProvider
    {
        bool Ready { get; }
        /// Mağazanın yerel para birimindeki fiyatı ("29,99 TL"); bilinmiyorsa boş.
        string Price { get; }
        /// purchased(ürün kimliği): satın alma, geri yükleme ya da daha önceki satın alımın bulunması.
        void Init(Action<string> purchased);
        /// done(başarılı, hata metni). Kullanıcı vazgeçtiyse hata metni boştur.
        void Buy(Action<bool, string> done);
        void Restore(Action<bool, string> done);
    }

    public static class StoreFactory
    {
        public static IStoreProvider Create()
        {
            if (Application.isEditor) return new EditorStore();
            bool mobile = Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer;
            return mobile ? new UnityIapStore() : (IStoreProvider)new NoStore();
        }
    }

    public class NoStore : IStoreProvider
    {
        public bool Ready => false;
        public string Price => "";
        public void Init(Action<string> purchased) { }
        public void Buy(Action<bool, string> done) => done(false, "Bu cihazda mağaza yok.");
        public void Restore(Action<bool, string> done) => done(false, "Bu cihazda mağaza yok.");
    }

    /// Unity IAP 5: tek bir tüketilmeyen ürün ("Reklamsız + Destek"). Açılışta önceki satın alımlar da çekilir,
    /// böylece yeniden kurulumda ya da yeni telefonda destek kendiliğinden geri gelir.
    public class UnityIapStore : IStoreProvider
    {
        StoreController sc;
        Product product;
        Action<string> purchased;
        Action<bool, string> buyDone;

        public bool Ready => product != null && product.availableToPurchase;
        public string Price => product?.metadata?.localizedPriceString ?? "";

        public async void Init(Action<string> purchased)
        {
            this.purchased = purchased;
            try
            {
                sc = UnityIAPServices.StoreController();
                sc.OnPurchasePending += OnPending;
                sc.OnPurchaseFailed += f => Finish(false, f.FailureReason == PurchaseFailureReason.UserCancelled ? "" : "Satın alma tamamlanamadı.");
                sc.OnPurchaseDeferred += d => Finish(false, "Satın alma onay bekliyor. Onaylanınca kendiliğinden açılır.");
                sc.OnPurchaseConfirmed += o => { if (o is FailedOrder f) Debug.LogWarning("IAP onaylanamadı: " + f.Details); };
                sc.OnProductsFetched += list =>
                {
                    product = list.FirstOrDefault(p => p.definition.id == SupportSim.ProductId);
                    sc.FetchPurchases();
                };
                sc.OnProductsFetchFailed += f => Debug.LogWarning("IAP ürün alınamadı: " + f.FailureReason);
                sc.OnPurchasesFetched += orders =>
                {
                    foreach (var o in orders.ConfirmedOrders) Grant(o);
                    foreach (var o in orders.PendingOrders) OnPending(o);
                };
                await sc.Connect();
                sc.FetchProducts(new List<ProductDefinition> { new ProductDefinition(SupportSim.ProductId, ProductType.NonConsumable) });
            }
            catch (Exception e)
            {
                Debug.LogWarning("IAP başlatılamadı: " + e.Message);
            }
        }

        void Grant(Order o)
        {
            foreach (var it in o.CartOrdered.Items())
                if (it.Product?.definition != null) purchased?.Invoke(it.Product.definition.id);
        }

        // satın alma önce oyuncuya verilir, sonra mağazaya onaylanır (Unity'nin önerdiği sıra)
        void OnPending(PendingOrder o)
        {
            Grant(o);
            sc.ConfirmPurchase(o);
            Finish(true, "");
        }

        void Finish(bool ok, string err)
        {
            var d = buyDone;
            buyDone = null;
            d?.Invoke(ok, err);
        }

        public void Buy(Action<bool, string> done)
        {
            if (!Ready) { done(false, "Mağazaya bağlanılamadı. İnternet bağlantını kontrol et."); return; }
            buyDone = done;
            sc.PurchaseProduct(product);
        }

        public void Restore(Action<bool, string> done)
        {
            if (sc == null) { done(false, "Mağazaya bağlanılamadı."); return; }
            sc.RestoreTransactions((ok, err) =>
            {
                if (ok) sc.FetchPurchases();
                done(ok, ok ? "" : "Geri yükleme başarısız. Biraz sonra tekrar dene.");
            });
        }
    }

    /// Editörde gerçek mağaza yerine: satın alma hemen başarılı olur. Geri yükleme yalnızca editörde daha önce
    /// "satın alındıysa" destek verir (PlayerPrefs "ed_bought"); destekçiyi sıfırlamak için Reklamdaki Oyun menüsünü kullan.
    public class EditorStore : IStoreProvider
    {
        Action<string> purchased;
        public bool Ready => true;
        public string Price => "29,99 TL";
        public void Init(Action<string> purchased) => this.purchased = purchased;

        public void Buy(Action<bool, string> done)
        {
            PlayerPrefs.SetInt("ed_bought", 1);
            purchased?.Invoke(SupportSim.ProductId);
            done(true, "");
        }

        public void Restore(Action<bool, string> done)
        {
            bool had = PlayerPrefs.GetInt("ed_bought", 0) == 1;
            if (had) purchased?.Invoke(SupportSim.ProductId);
            done(true, "");
        }
    }
}
