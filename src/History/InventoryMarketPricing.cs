using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace IamgriBetter.History;

internal static partial class InventoryShop
{
    private static int stockDay = -1;
    private static int pricePeriod = 30;
    private static object marketPriceChart;
    private static readonly double[] WearPriceFactors = { 1.65, 1.24, 1.0, .86, .73 };
    private static int MarketDay => (int)(GlobalValues.CurrentDate.Ticks / TimeSpan.TicksPerDay);

    private static uint ItemHash(string id)
    {
        uint hash = 2166136261;
        foreach (char value in id) hash = unchecked((hash ^ value) * 16777619);
        return hash;
    }

    private static int MarketQuote(Product product, int day, double factor = 1)
        => product.Group == "key" ? product.Price : MarketQuote(product.Price, ItemHash(product.Id), day, factor);

    private static double WearPriceFactor(decimal wear, decimal reference)
        => WearPriceFactors[WearGrade(wear)] / WearPriceFactors[WearGrade(reference)];

    private static void ClearMarketPriceChart()
    {
        if (marketPriceChart == null) return;
        ui.CallOn(marketPriceChart, "Destroy");
        marketPriceChart = null;
    }

    private static int MarketQuote(int baseline, uint hash, int day, double factor)
    {
        double phase = (hash % 6283) / 1000d;
        double season = .12 * Math.Sin(day / 42d + phase) + .11 * Math.Sin(day / 14d + phase * 3);
        double demand = .09 * Math.Sin(day / 5d + phase * 5) + .025 * Math.Sin(day * 1.7 + phase * 7);
        double market = .08 * Math.Sin(day / 68d) + .04 * Math.Sin(day / 12d);
        return (int)Math.Clamp(Math.Round(baseline * factor * (1 + season + demand + market)), 1d, int.MaxValue);
    }

    private static void UpdateMarketDate()
    {
        int today = MarketDay;
        if (stockDay == today) return;
        stockDay = today;
        marketStock.Clear();
    }

    private const float PriceHistoryHeight = 272;

    private static void DrawPriceHistory(GameObject body, Product item, float y, float width, Action changePeriod)
    {
        var card = Surface(body, "MarketPriceHistory", 0, y, width, PriceHistoryHeight, ui.Colour("Well"), QuietLine, 12);
        Text(card, Local("История цены", "Price history"), 16, 8, width - 246, 33, 21, true);
        int[] periods = { 30, 90, 365 };
        for (int i = 0; i < periods.Length; i++)
        {
            int period = periods[i];
            Button(card, "PricePeriod-" + period, period == 365 ? Local("Год", "1 year") : period + Local(" дн.", " d"),
                width - 220 + i * 68, 10, 64, 28, pricePeriod == period, () =>
                {
                    pricePeriod = period;
                    changePeriod();
                });
        }
        int start = Math.Max(0, stockDay - pricePeriod);
        int steps = Math.Min(61, stockDay - start);
        uint hash = ItemHash(item.Id);
        var chartType = ui.Type("LineChart");
        var pointType = ui.Core.GetType("LineChart+Point", throwOnError: true);
        marketPriceChart = Activator.CreateInstance(chartType, card, 12f, 48f, width - 24f, PriceHistoryHeight - 78f, clicks);
        var points = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(pointType));
        var value = pointType.GetField("V");
        var label = pointType.GetField("Label");
        var tip = pointType.GetField("Tip");
        var dot = pointType.GetField("Dot");
        for (int i = 0; i <= steps; i++)
        {
            int day = start + (stockDay - start) * i / Math.Max(1, steps);
            var date = new DateTime(day * TimeSpan.TicksPerDay);
            int price = MarketQuote(item.Price, hash, day, 1);
            var point = Activator.CreateInstance(pointType, nonPublic: true);
            value.SetValue(point, (float)price);
            label.SetValue(point, date.ToString("dd.MM"));
            tip.SetValue(point, $"{date:dd.MM.yyyy}\n{Credits(price)}");
            dot.SetValue(point, ui.Accent);
            points.Add(point);
        }
        chartType.GetField("Format").SetValue(marketPriceChart, "'$'#,0");
        chartType.GetField("MinStep").SetValue(marketPriceChart, 1f);
        chartType.GetField("LastDotOnly").SetValue(marketPriceChart, true);
        ui.CallOn(marketPriceChart, "Colours", ui.Accent, (ui.Accent & 0xFFFFFF00u) | 0x4Au);
        ui.CallOn(marketPriceChart, "Set", points);
        Text(card, Local("Цена до поправки на износ", "Price before wear adjustment"),
            16, PriceHistoryHeight - 28, width - 32, 20, 13, false);
    }
}
