using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Binance.Net.Clients;
using Binance.Net.Enums;

namespace POPOUTMYD
{
    class Program
    {
        static KlineInterval selectedInterval = KlineInterval.FiveMinutes;
        static string selectedSymbol = "BTCUSDT";
        static bool running = true;
        static bool showMenu = false;
        static readonly object lockObj = new object();

        static async Task Main(string[] args)
        {
            // Detectar si está en VSCode
            bool isVSCode = Environment.GetEnvironmentVariable("TERM_PROGRAM") == "vscode" ||
                           Environment.GetEnvironmentVariable("VSCODE_PID") != null;

            Console.Title = "Crypto Terminal Pro";
            Console.CursorVisible = false;

            // VSCode usa UTF-8 por defecto
            if (!isVSCode)
            {
                Console.OutputEncoding = Encoding.UTF8;
            }

            // NO intentar cambiar tamaño en VSCode
            if (!isVSCode)
            {
                try
                {
                    Console.SetWindowSize(150, 50);
                    Console.SetBufferSize(150, 50);
                }
                catch { }
            }

            Console.Clear();
            var futuresClient = new BinanceRestClient();

            var updateTask = Task.Run(async () =>
            {
                while (running)
                {
                    if (!showMenu)
                    {
                        await UpdateScreen(futuresClient);
                    }
                    await Task.Delay(1500);
                }
            });

            var keyTask = Task.Run(() =>
            {
                while (running)
                {
                    if (Console.KeyAvailable)
                    {
                        var key = Console.ReadKey(true);
                        HandleKeyPress(key);
                    }
                    Thread.Sleep(50);
                }
            });

            await Task.WhenAll(updateTask, keyTask);
            Console.Clear();
            Console.CursorVisible = true;
        }

        static void HandleKeyPress(ConsoleKeyInfo key)
        {
            lock (lockObj)
            {
                if (key.Key == ConsoleKey.S)
                {
                    ShowSymbolSearch();
                    return;
                }

                if (key.Key == ConsoleKey.Escape || key.Key == ConsoleKey.Q)
                {
                    running = false;
                    return;
                }

                KlineInterval newInterval = selectedInterval;
                if (key.Key == ConsoleKey.D1) newInterval = KlineInterval.OneMinute;
                else if (key.Key == ConsoleKey.D2) newInterval = KlineInterval.FiveMinutes;
                else if (key.Key == ConsoleKey.D3) newInterval = KlineInterval.FifteenMinutes;
                else if (key.Key == ConsoleKey.D4) newInterval = KlineInterval.ThirtyMinutes;
                else if (key.Key == ConsoleKey.D5) newInterval = KlineInterval.OneHour;
                else if (key.Key == ConsoleKey.D6) newInterval = KlineInterval.FourHour;
                else if (key.Key == ConsoleKey.D7) newInterval = KlineInterval.OneDay;
                else if (key.Key == ConsoleKey.D8) newInterval = KlineInterval.ThreeDay;
                else if (key.Key == ConsoleKey.D9) newInterval = KlineInterval.OneWeek;
                else if (key.Key == ConsoleKey.D0) newInterval = KlineInterval.OneMonth;

                selectedInterval = newInterval;
            }
        }

        static void ShowSymbolSearch()
        {
            showMenu = true;
            Console.Clear();
            Console.CursorVisible = true;

            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("\n  ┌─────────────────────────────────────────────────────────────┐");
            Console.WriteLine("  │              BUSCAR PAR DE TRADING                          │");
            Console.WriteLine("  └─────────────────────────────────────────────────────────────┘");
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine("\n  Ejemplos: BTC/USDT, ETH/USDT, JUP/USDT, SAND/USDT, SOL/USDT");
            Console.ResetColor();

            Console.Write("\n  → ");
            string input = Console.ReadLine()?.Trim().ToUpper();

            if (!string.IsNullOrEmpty(input))
            {
                string symbol = input.Replace("/", "").Replace(" ", "");
                if (!symbol.EndsWith("USDT"))
                {
                    symbol += "USDT";
                }
                selectedSymbol = symbol;
            }

            Console.CursorVisible = false;
            showMenu = false;
        }

        static async Task UpdateScreen(BinanceRestClient client)
        {
            try
            {
                KlineInterval currentInterval;
                string currentSymbol;

                lock (lockObj)
                {
                    currentInterval = selectedInterval;
                    currentSymbol = selectedSymbol;
                }

                var tickerTask = client.UsdFuturesApi.ExchangeData.GetTickerAsync(currentSymbol);
                var markPriceTask = client.UsdFuturesApi.ExchangeData.GetMarkPriceAsync(currentSymbol);
                var candlesTask = client.UsdFuturesApi.ExchangeData.GetKlinesAsync(currentSymbol, currentInterval, limit: 60);

                await Task.WhenAll(tickerTask, markPriceTask, candlesTask);

                if (!tickerTask.Result.Success)
                {
                    ShowError($"'{currentSymbol}' no disponible");
                    await Task.Delay(2000);
                    selectedSymbol = "BTCUSDT";
                    return;
                }

                var ticker = tickerTask.Result.Data;
                var markPrice = markPriceTask.Result.Data;
                var candles = candlesTask.Result.Data.ToList();

                lock (lockObj)
                {
                    RenderScreen(ticker, markPrice, candles, currentInterval, currentSymbol);
                }
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
        }

        static void ShowError(string message)
        {
            lock (lockObj)
            {
                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("\n\n  ✖ ERROR: " + message);
                Console.ResetColor();
            }
        }

        static void RenderScreen(Binance.Net.Interfaces.IBinance24HPrice ticker,
                                 Binance.Net.Interfaces.IBinanceFuturesMarkPrice markPrice,
                                 List<Binance.Net.Interfaces.IBinanceKline> candles,
                                 KlineInterval interval,
                                 string symbol)
        {
            Console.Clear();

            var price = ticker.LastPrice;
            var change24h = ticker.PriceChangePercent;
            var volume = ticker.Volume;
            var high24h = ticker.HighPrice;
            var low24h = ticker.LowPrice;
            var mark = markPrice.MarkPrice;
            var fundingRate = markPrice.FundingRate;
            var priceChange = price - ticker.OpenPrice;
            bool isUp = priceChange >= 0;

            // Header
            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine($"  {symbol.Replace("USDT", "/USDT")}  │  {GetIntervalName(interval)}  │  {DateTime.Now:HH:mm:ss}");
            Console.ResetColor();

            Console.ResetColor();
            Console.WriteLine();

            // Precio principal
            Console.ForegroundColor = isUp ? ConsoleColor.Green : ConsoleColor.Red;
            Console.WriteLine($"  ${price:N2}  {(isUp ? "▲" : "▼")} {Math.Abs(change24h):0.00}%  ({(isUp ? "+" : "")}{priceChange:N2})");
            Console.ResetColor();
            Console.WriteLine();

            // Stats
            Console.ForegroundColor = ConsoleColor.Gray;
            Console.WriteLine($"  Mark: ${mark:N2}  │  H: ${high24h:N2}  │  L: ${low24h:N2}  │  Fund: {fundingRate * 100:F4}%  │  Vol: {volume:N2}");
            Console.ResetColor();
            Console.WriteLine();

            Console.ResetColor();
            Console.WriteLine();

            // Gráfico
            DrawCandleChart(candles);

            Console.WriteLine();
            Console.ResetColor();

            Console.ForegroundColor = ConsoleColor.DarkCyan;
            Console.WriteLine("  [1]1m [2]5m [3]15m [4]30m [5]1h [6]4h [7]1d [8]3d [9]1w [0]1M  │  [S] Par  │  [Q/ESC] Salir");
            Console.ResetColor();
            Console.WriteLine();
        }

        static void DrawCandleChart(List<Binance.Net.Interfaces.IBinanceKline> candles)
        {
            if (candles == null || !candles.Any()) return;

            var highs = candles.Select(c => c.HighPrice).ToList();
            var lows = candles.Select(c => c.LowPrice).ToList();

            decimal maxPrice = highs.Max();
            decimal minPrice = lows.Min();
            decimal range = maxPrice - minPrice;
            int chartHeight = 24;

            // Stats
            int greenCandles = candles.Count(c => c.ClosePrice >= c.OpenPrice);
            int redCandles = candles.Count - greenCandles;

         
            Console.ResetColor();
     

            for (int row = chartHeight; row >= 0; row--)
            {
                decimal priceLevel = minPrice + (range * row / chartHeight);
                Console.Write($"  {priceLevel,11:N2} │ ");

                for (int i = 0; i < candles.Count; i++)
                {
                    var candle = candles[i];
                    bool isGreen = candle.ClosePrice >= candle.OpenPrice;

                    decimal high = candle.HighPrice;
                    decimal low = candle.LowPrice;
                    decimal open = candle.OpenPrice;
                    decimal close = candle.ClosePrice;
                    decimal bodyTop = Math.Max(open, close);
                    decimal bodyBottom = Math.Min(open, close);

                    char symbol = ' ';

                    if (priceLevel <= high && priceLevel >= low)
                    {
                        if (priceLevel <= bodyTop && priceLevel >= bodyBottom)
                        {
                            symbol = '█';
                        }
                        else
                        {
                            symbol = '│';
                        }
                    }

                    if (symbol != ' ')
                    {
                        Console.ForegroundColor = isGreen ? ConsoleColor.Green : ConsoleColor.Red;
                        Console.Write(symbol);
                        Console.ResetColor();
                    }
                    else
                    {
                        Console.Write(' ');
                    }
                }
                Console.WriteLine();
            }

            Console.Write("               └");

            // Info última vela
            var last = candles.Last();
            bool lastGreen = last.ClosePrice >= last.OpenPrice;
            Console.ResetColor();
        }

        static string GetIntervalName(KlineInterval interval)
        {
            if (interval == KlineInterval.OneMinute) return "1m";
            if (interval == KlineInterval.FiveMinutes) return "5m";
            if (interval == KlineInterval.FifteenMinutes) return "15m";
            if (interval == KlineInterval.ThirtyMinutes) return "30m";
            if (interval == KlineInterval.OneHour) return "1h";
            if (interval == KlineInterval.FourHour) return "4h";
            if (interval == KlineInterval.OneDay) return "1d";
            if (interval == KlineInterval.ThreeDay) return "3d";
            if (interval == KlineInterval.OneWeek) return "1w";
            if (interval == KlineInterval.OneMonth) return "1M";
            return interval.ToString();
        }
    }
}