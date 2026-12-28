#if DOMINO_RUBIES
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine.Purchasing;

// Only instantiate for a configured mobile storefront. Restored pending orders
// use exactly the same delivery path as new purchases.
public sealed class RubyStore : IDisposable
{
    readonly DominoSession session;
    readonly string[] products;
    readonly string store,account;
    readonly Action<string,bool> notify;
    readonly StoreController controller;
    readonly HashSet<string> sending = new HashSet<string>();
    readonly Dictionary<string,string> prices = new Dictionary<string,string>();
    bool disposed;
    public string Price => prices.Values.FirstOrDefault();
    public string PriceFor(string id) => id!=null && prices.TryGetValue(id,out var price) ? price : null;
    public bool Busy { get; private set; }

    public RubyStore(DominoSession session,string store,string account,string product,Action<string,bool> notify)
        : this(session,store,account,string.IsNullOrEmpty(product)?Array.Empty<string>():new[]{product},notify) {}

    public RubyStore(DominoSession session,string store,string account,string[] products,Action<string,bool> notify)
    {
        this.session=session;
        this.store=store;
        this.account=account;
        this.products=(products??Array.Empty<string>()).Where(id=>!string.IsNullOrWhiteSpace(id)).Distinct().ToArray();
        this.notify=notify;
        controller=UnityIAPServices.StoreController();
        controller.OnProductsFetched+=Products;
        controller.OnPurchasePending+=Deliver;
        controller.OnPurchasesFetched+=Restore;
        controller.OnPurchaseFailed+=Failed;
        controller.OnPurchaseDeferred+=Deferred;
        controller.OnPurchaseConfirmed+=Confirmed;
        controller.OnProductsFetchFailed+=ProductsFailed;
        controller.OnPurchasesFetchFailed+=OrdersFailed;
        controller.OnStoreDisconnected+=Disconnected;
    }

    public async void Connect()
    {
        try
        {
            if (products.Length==0) { Unavailable(); return; }
            await controller.Connect();
            if (disposed) return;
            if (store=="apple") controller.AppleStoreExtendedService.SetAppAccountToken(Guid.Parse(account));
            else controller.GooglePlayStoreExtendedService.SetObfuscatedAccountId(account);
            controller.FetchProducts(products.Select(id=>new ProductDefinition(id,ProductType.Consumable)).ToList());
        }
        catch (Exception) { Unavailable(); }
    }

    void Products(List<Product> fetched)
    {
        prices.Clear();
        foreach (var id in products)
        {
            var pack=fetched.FirstOrDefault(p=>p.definition.id==id && p.availableToPurchase);
            if (pack!=null) prices[id]=pack.metadata.localizedPriceString;
        }
        if (prices.Count==0) { Unavailable(); return; }
        notify(null,false);
        controller.FetchPurchases();
    }

    public void Buy()
    {
        if (products.Length>0) Buy(products[0]);
    }

    public void Buy(string productId)
    {
        if (disposed || Busy || string.IsNullOrEmpty(productId) || !prices.ContainsKey(productId)) return;
        Busy=true;
        try { controller.PurchaseProduct(productId); }
        catch (Exception) { Unavailable(); }
    }

    void Restore(Orders orders)
    {
        foreach (var order in orders.PendingOrders) Deliver(order);
    }

    async void Deliver(PendingOrder order)
    {
        if (disposed) return;
        string matchedProductId=order.CartOrdered.Items()
            .Select(i=>i.Product?.definition?.id)
            .FirstOrDefault(id=>!string.IsNullOrEmpty(id) && Array.IndexOf(products,id)>=0);
        if (string.IsNullOrEmpty(matchedProductId)) return;
        string proof=store=="apple" ? order.Info.Apple?.jwsRepresentation : order.Info.Google?.PurchaseToken;
        if (string.IsNullOrEmpty(proof)) { Unavailable(); return; }
        if (!sending.Add(proof)) return;
        try
        {
            if (!await session.Redeem(store,proof,matchedProductId) || disposed) return;
            controller.ConfirmPurchase(order);
            notify("Rubies delivered.",true);
        }
        catch (Exception)
        {
            if (!disposed) notify("Verification pending. Reopen the game to retry.",false);
        }
        finally { sending.Remove(proof); Busy=false; }
    }

    void Unavailable() { Busy=false; prices.Clear(); if (!disposed) notify("Store unavailable.",false); }
    void Disconnected(StoreConnectionFailureDescription _) => Unavailable();
    void ProductsFailed(ProductFetchFailed _) => Unavailable();
    void OrdersFailed(PurchasesFetchFailureDescription _) => Unavailable();
    void Failed(FailedOrder _) { Busy=false; notify("Purchase did not complete.",false); }
    void Deferred(DeferredOrder _) { Busy=false; notify("Awaiting store approval.",false); }
    void Confirmed(Order order)
    {
        if (order is FailedOrder) notify("Store confirmation pending. Reopen the game to retry.",false);
    }

    public void Dispose()
    {
        disposed=true;
        controller.OnProductsFetched-=Products;
        controller.OnPurchasePending-=Deliver;
        controller.OnPurchasesFetched-=Restore;
        controller.OnPurchaseFailed-=Failed;
        controller.OnPurchaseDeferred-=Deferred;
        controller.OnPurchaseConfirmed-=Confirmed;
        controller.OnProductsFetchFailed-=ProductsFailed;
        controller.OnPurchasesFetchFailed-=OrdersFailed;
        controller.OnStoreDisconnected-=Disconnected;
    }
}
#endif
