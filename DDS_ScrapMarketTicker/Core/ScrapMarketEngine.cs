using System;
using System.Collections.Generic;
using DDS_ModFramework.UI;
using UnityEngine;

namespace DDS_ScrapMarketTicker.Core
{
    public enum AssetKind
    {
        Commodity,
        Crypto,
        Stock
    }

    public sealed class MarketAssetDef
    {
        public string Symbol;
        public string Name;
        public AssetKind Kind;
        public float BasePrice;
        public float MinPrice;
        public float MaxPrice;
        public float Volatility;
        public bool LinkedToScrap;
        public ScrapMaterial LinkedMaterial;
        public Color Accent;
    }

    [Serializable]
    public sealed class AssetStateSave
    {
        public string symbol;
        public float price;
        public float prevPrice;
        public float drift;
        public int sharesOwned;
        public float avgBuyPrice;
        public List<float> history = new List<float>();
    }

    [Serializable]
    public sealed class MarketTickerSaveData
    {
        public int lastTickDay = -1;
        public int lastTickHour = -1;
        public int realizedProfit = 0;
        public int totalTrades = 0;
        public string latestHeadline = "Markets open. Watch Scrap Yard commodities & ScrapCrypto!";
        public List<AssetStateSave> assets = new List<AssetStateSave>();
        public List<string> newsFeed = new List<string>();
    }

    public static class ScrapMarketEngine
    {
        public const float FeeRate = 0.02f;
        public const int HistoryCap = 24;

        public static readonly List<MarketAssetDef> Catalog = new List<MarketAssetDef>
        {
            new MarketAssetDef
            {
                Symbol = "COPR",
                Name = "Copper Futures",
                Kind = AssetKind.Commodity,
                BasePrice = 75f,
                MinPrice = 35f,
                MaxPrice = 165f,
                Volatility = 0.085f,
                LinkedToScrap = true,
                LinkedMaterial = ScrapMaterial.Bakir,
                Accent = new Color(0.92f, 0.52f, 0.24f, 1f)
            },
            new MarketAssetDef
            {
                Symbol = "EWST",
                Name = "E-Waste Index",
                Kind = AssetKind.Commodity,
                BasePrice = 50f,
                MinPrice = 22f,
                MaxPrice = 120f,
                Volatility = 0.095f,
                LinkedToScrap = true,
                LinkedMaterial = ScrapMaterial.Elektronik,
                Accent = new Color(0.32f, 0.78f, 0.96f, 1f)
            },
            new MarketAssetDef
            {
                Symbol = "ALUM",
                Name = "Aluminum Spot",
                Kind = AssetKind.Commodity,
                BasePrice = 28f,
                MinPrice = 14f,
                MaxPrice = 68f,
                Volatility = 0.070f,
                LinkedToScrap = true,
                LinkedMaterial = ScrapMaterial.Aluminyum,
                Accent = new Color(0.72f, 0.80f, 0.88f, 1f)
            },
            new MarketAssetDef
            {
                Symbol = "SCRP",
                Name = "ScrapCoin",
                Kind = AssetKind.Crypto,
                BasePrice = 42f,
                MinPrice = 8f,
                MaxPrice = 240f,
                Volatility = 0.20f,
                LinkedToScrap = false,
                Accent = new Color(0.95f, 0.76f, 0.20f, 1f)
            },
            new MarketAssetDef
            {
                Symbol = "DUMP",
                Name = "DumpsterDAO",
                Kind = AssetKind.Crypto,
                BasePrice = 18f,
                MinPrice = 3f,
                MaxPrice = 140f,
                Volatility = 0.26f,
                LinkedToScrap = false,
                Accent = new Color(0.76f, 0.44f, 0.96f, 1f)
            },
            new MarketAssetDef
            {
                Symbol = "AUTO",
                Name = "Harbor Auto Trust",
                Kind = AssetKind.Stock,
                BasePrice = 110f,
                MinPrice = 60f,
                MaxPrice = 210f,
                Volatility = 0.065f,
                LinkedToScrap = false,
                Accent = new Color(0.24f, 0.84f, 0.56f, 1f)
            }
        };

        private static readonly (string symbol, float driftDelta, string text)[] RumorTemplates =
        {
            ("COPR", +0.10f, "Regional grid rebuild sparks rush for scrap copper!"),
            ("COPR", -0.09f, "Bulk copper shipment arrives at harbor, cooling spot rates."),
            ("EWST", +0.12f, "Chip shortage drives recyclers to pay premium for e-waste!"),
            ("EWST", -0.08f, "Electronics recycler backlog temporarily drags EWST lower."),
            ("ALUM", +0.08f, "Boatyard hull orders lift Harbor Aluminum demand."),
            ("SCRP", +0.20f, "Viral Twixel streamer pumps ScrapCoin — retail FOMO surges!"),
            ("SCRP", -0.18f, "Whale wallet dumps 50,000 SCRP on thin order book!"),
            ("DUMP", +0.25f, "DumpsterDAO launches meme staking pool — to the landfill moon!"),
            ("DUMP", -0.22f, "DumpsterDAO dev accidentally burned treasury keys — panic dip!"),
            ("AUTO", +0.07f, "Weekend used car buyers flood town — Harbor Auto Trust rallies."),
            ("AUTO", -0.07f, "Rising fuel prices weigh on Used Auto Trust valuations.")
        };

        private static MarketTickerSaveData _save = new MarketTickerSaveData();
        private static readonly Dictionary<string, AssetStateSave> _stateMap = new Dictionary<string, AssetStateSave>(StringComparer.OrdinalIgnoreCase);

        public static string LatestHeadline => _save.latestHeadline;
        public static IReadOnlyList<string> NewsFeed => _save.newsFeed;
        public static int RealizedProfit => _save.realizedProfit;
        public static int TotalTrades => _save.totalTrades;

        public static event Action Changed;

        public static void Initialize()
        {
            EnsureAssetStates();
        }

        public static void EnsureAssetStates()
        {
            if (_save.assets == null) _save.assets = new List<AssetStateSave>();
            if (_save.newsFeed == null) _save.newsFeed = new List<string>();
            _stateMap.Clear();

            foreach (var s in _save.assets)
            {
                if (s != null && !string.IsNullOrEmpty(s.symbol))
                {
                    if (s.history == null) s.history = new List<float>();
                    _stateMap[s.symbol] = s;
                }
            }

            foreach (var def in Catalog)
            {
                if (!_stateMap.TryGetValue(def.Symbol, out var st))
                {
                    st = new AssetStateSave
                    {
                        symbol = def.Symbol,
                        price = def.BasePrice,
                        prevPrice = def.BasePrice,
                        drift = 0f,
                        sharesOwned = 0,
                        avgBuyPrice = 0f,
                        history = new List<float>()
                    };
                    // Seed initial 10-point history for a nice chart right away
                    float p = def.BasePrice;
                    for (int i = 0; i < 10; i++)
                    {
                        float step = UnityEngine.Random.Range(-def.Volatility * 0.5f, def.Volatility * 0.5f);
                        p = Mathf.Clamp(p * (1f + step), def.MinPrice, def.MaxPrice);
                        st.history.Add((float)Math.Round(p, 2));
                    }
                    st.prevPrice = st.history[st.history.Count - 2];
                    st.price = st.history[st.history.Count - 1];
                    _save.assets.Add(st);
                    _stateMap[def.Symbol] = st;
                }
            }
        }

        public static AssetStateSave GetState(string symbol)
        {
            EnsureAssetStates();
            _stateMap.TryGetValue(symbol, out var st);
            return st;
        }

        public static MarketAssetDef GetDef(string symbol)
        {
            return Catalog.Find(c => string.Equals(c.Symbol, symbol, StringComparison.OrdinalIgnoreCase));
        }

        public static float GetChangePercent(string symbol)
        {
            var st = GetState(symbol);
            if (st == null || st.prevPrice <= 0.01f) return 0f;
            return ((st.price - st.prevPrice) / st.prevPrice) * 100f;
        }

        /// <summary>
        /// Returns a multiplier (0.75..1.45) applied to ScrapMarket for commodities linked to ScrapEx.
        /// </summary>
        public static float GetScrapMarketBias(ScrapMaterial material)
        {
            foreach (var def in Catalog)
            {
                if (def.LinkedToScrap && def.LinkedMaterial == material)
                {
                    var st = GetState(def.Symbol);
                    if (st != null && def.BasePrice > 0f)
                    {
                        float ratio = st.price / def.BasePrice;
                        return Mathf.Clamp(0.75f + (ratio - 1f) * 0.45f + 0.25f, 0.72f, 1.48f);
                    }
                }
            }
            return 1f;
        }

        /// <summary>
        /// Returns a subtle valuation multiplier (0.88..1.18) for UsedCarMarket tied to AUTO stock.
        /// </summary>
        public static float GetUsedCarIndexMultiplier()
        {
            var def = GetDef("AUTO");
            var st = GetState("AUTO");
            if (def == null || st == null || def.BasePrice <= 0f) return 1f;
            return Mathf.Clamp(1f + (st.price / def.BasePrice - 1f) * 0.22f, 0.88f, 1.18f);
        }

        public static void PollClockTick()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null) return;

            if (_save.lastTickDay != tod.Day || _save.lastTickHour != tod.Hour)
            {
                bool firstInit = _save.lastTickDay < 0;
                _save.lastTickDay = tod.Day;
                _save.lastTickHour = tod.Hour;
                if (!firstInit)
                {
                    SimulateTick(announceBigMoves: true);
                }
            }
        }

        public static void SimulateTick(bool announceBigMoves = false)
        {
            EnsureAssetStates();

            // 35% chance to emit a market news catalyst
            if (UnityEngine.Random.value < 0.35f)
            {
                var rumor = RumorTemplates[UnityEngine.Random.Range(0, RumorTemplates.Length)];
                var targetState = GetState(rumor.symbol);
                if (targetState != null)
                {
                    targetState.drift = Mathf.Clamp(targetState.drift + rumor.driftDelta, -0.35f, 0.35f);
                }
                int day = TimeOfDay.Instance != null ? TimeOfDay.Instance.Day : 1;
                int hr = TimeOfDay.Instance != null ? TimeOfDay.Instance.Hour : 12;
                _save.latestHeadline = $"[{rumor.symbol}] {rumor.text}";
                _save.newsFeed.Insert(0, $"D{day} {hr:00}:00  {_save.latestHeadline}");
                if (_save.newsFeed.Count > 14)
                    _save.newsFeed.RemoveRange(14, _save.newsFeed.Count - 14);
            }

            string bigMoverMsg = null;
            float biggestAbsPct = 0f;

            foreach (var def in Catalog)
            {
                var st = GetState(def.Symbol);
                if (st == null) continue;

                st.prevPrice = st.price;

                // Mean reversion + momentum drift + random shock
                float meanPull = (def.BasePrice - st.price) / def.BasePrice * 0.14f;
                float noise = UnityEngine.Random.Range(-def.Volatility, def.Volatility);
                float pctMove = noise + st.drift + meanPull;
                st.drift *= 0.45f; // decay catalyst

                float next = Mathf.Clamp(st.price * (1f + pctMove), def.MinPrice, def.MaxPrice);
                st.price = (float)Math.Round(next, 2);

                st.history.Add(st.price);
                if (st.history.Count > HistoryCap)
                    st.history.RemoveAt(0);

                float changePct = GetChangePercent(def.Symbol);
                if (Mathf.Abs(changePct) >= 14f && Mathf.Abs(changePct) > biggestAbsPct)
                {
                    biggestAbsPct = Mathf.Abs(changePct);
                    string dir = changePct >= 0f ? "SURGED" : "DROPPED";
                    bigMoverMsg = $"ScrapEx Alert: {def.Symbol} {dir} {changePct:+0.0;-0.0}% (${st.price:F2})";
                }
            }

            if (announceBigMoves && !string.IsNullOrEmpty(bigMoverMsg))
            {
                DDSUIKit.Toast(bigMoverMsg, ScreenToast.Tone.Info);
            }

            Changed?.Invoke();
        }

        public static int GetAvailableFunds()
        {
            int card = CreditCard.Instance != null ? CreditCard.Instance.Balance : 0;
            int cash = PlayerEconomy.Instance != null ? PlayerEconomy.Instance.Money : 0;
            return card + cash;
        }

        public static bool TryBuy(string symbol, int quantity, out string feedback)
        {
            feedback = "";
            if (quantity <= 0) { feedback = "Invalid quantity."; return false; }

            var def = GetDef(symbol);
            var st = GetState(symbol);
            if (def == null || st == null) { feedback = "Asset not found."; return false; }

            int gross = Mathf.Max(1, Mathf.CeilToInt(st.price * quantity));
            int fee = Mathf.Max(1, Mathf.RoundToInt(gross * FeeRate));
            int totalCost = gross + fee;

            bool paidCard = false;
            if (CreditCard.Instance != null && CreditCard.Instance.Balance >= totalCost)
            {
                CreditCard.Instance.TryWithdraw(totalCost);
                paidCard = true;
            }
            else if (PlayerEconomy.Instance != null && PlayerEconomy.Instance.Money >= totalCost)
            {
                PlayerEconomy.Instance.TrySpend(totalCost);
            }
            else if (CreditCard.Instance != null && PlayerEconomy.Instance != null &&
                     CreditCard.Instance.Balance + PlayerEconomy.Instance.Money >= totalCost)
            {
                int fromCard = CreditCard.Instance.Balance;
                if (fromCard > 0) CreditCard.Instance.TryWithdraw(fromCard);
                PlayerEconomy.Instance.TrySpend(totalCost - fromCard);
                paidCard = fromCard > 0;
            }
            else
            {
                feedback = $"Need ${totalCost} (incl. ${fee} fee).";
                return false;
            }

            float prevValue = st.sharesOwned * st.avgBuyPrice;
            st.sharesOwned += quantity;
            st.avgBuyPrice = (prevValue + totalCost) / st.sharesOwned;
            _save.totalTrades++;

            BankLedger.Log($"ScrapEx Buy {quantity}x {def.Symbol}", -totalCost, paidCard);
            feedback = $"Bought {quantity}x {def.Symbol} for ${totalCost} (fee ${fee}).";
            Changed?.Invoke();
            return true;
        }

        public static bool TrySell(string symbol, int quantity, out string feedback)
        {
            feedback = "";
            var def = GetDef(symbol);
            var st = GetState(symbol);
            if (def == null || st == null) { feedback = "Asset not found."; return false; }
            if (st.sharesOwned <= 0) { feedback = $"No {def.Symbol} held."; return false; }

            int sellQty = Mathf.Min(quantity, st.sharesOwned);
            int gross = Mathf.Max(1, Mathf.FloorToInt(st.price * sellQty));
            int fee = Mathf.Max(1, Mathf.RoundToInt(gross * FeeRate));
            int net = Mathf.Max(1, gross - fee);

            int costBasis = Mathf.RoundToInt(st.avgBuyPrice * sellQty);
            int profit = net - costBasis;
            _save.realizedProfit += profit;
            st.sharesOwned -= sellQty;
            if (st.sharesOwned == 0) st.avgBuyPrice = 0f;
            _save.totalTrades++;

            bool toCard = CreditCard.Instance != null;
            if (toCard)
                CreditCard.Instance.Deposit(net);
            else if (PlayerEconomy.Instance != null)
                PlayerEconomy.Instance.AddMoney(net);

            BankLedger.Log($"ScrapEx Sell {sellQty}x {def.Symbol}", net, toCard);
            string pnlTag = profit >= 0 ? $"+${profit}" : $"-${Mathf.Abs(profit)}";
            feedback = $"Sold {sellQty}x {def.Symbol} for ${net} (P/L: {pnlTag}).";
            Changed?.Invoke();
            return true;
        }

        public static float GetTotalPortfolioValue()
        {
            EnsureAssetStates();
            float sum = 0f;
            foreach (var st in _save.assets) sum += st.sharesOwned * st.price;
            return sum;
        }

        public static float GetTotalUnrealizedPnL()
        {
            EnsureAssetStates();
            float sum = 0f;
            foreach (var st in _save.assets)
            {
                if (st.sharesOwned > 0)
                    sum += st.sharesOwned * (st.price - st.avgBuyPrice);
            }
            return sum;
        }

        public static MarketTickerSaveData CaptureSave()
        {
            EnsureAssetStates();
            return _save;
        }

        public static void RestoreSave(MarketTickerSaveData data)
        {
            _save = data ?? new MarketTickerSaveData();
            EnsureAssetStates();
            Changed?.Invoke();
        }

        public static void ResetState()
        {
            _save = new MarketTickerSaveData();
            EnsureAssetStates();
            Changed?.Invoke();
        }
    }
}
