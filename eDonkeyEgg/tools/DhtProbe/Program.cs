using System;
using System.Net;
using System.Threading.Tasks;
using MonoTorrent.Client;
using MonoTorrent.Dht;

internal static class Program
{
    private static async Task Main()
    {
        Console.WriteLine("creating engine");
        var engine = new ClientEngine(new EngineSettings { ListenPort = 53411 });
        Console.WriteLine("engine ok");
        var dht = new DhtEngine(new IPEndPoint(IPAddress.Any, 53411));
        await engine.RegisterDhtAsync(dht);
        Console.WriteLine("dht registered");
        await dht.StartAsync();
        Console.WriteLine("dht started");
        for (int i = 0; i < 12; i++)
        {
            await Task.Delay(5000);
            Console.WriteLine("alive " + ((i + 1) * 5) + "s");
        }
        await engine.StopAllAsync(TimeSpan.FromSeconds(5));
        Console.WriteLine("done");
    }
}
