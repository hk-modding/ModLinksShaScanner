using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Xml;
using System.Threading.Tasks;
using System.Xml.Serialization;

namespace ModLinksScanner
{
    internal static class Program
    {
        private static readonly HttpClient _Client = new(
            new HttpClientHandler
            {
                MaxConnectionsPerServer = 16,
            }
        );

        private static async Task<bool> CheckLink(Manifest m, Link link)
        {
            Console.WriteLine($"{m.Name} #!#!#!# {link.URL}");

            return true;
        }

        private static async Task<bool> CheckSingleSha(Manifest m)
        {
            var res = await Task.WhenAll(m.Links.AsEnumerable().Select(x => CheckLink(m, x)));

            return res.All(x => x);
        }

        private static async Task ReadManifests(string path, XmlSerializer s, Action<Manifest> f)
        {
            using var reader = XmlReader.Create(path, new XmlReaderSettings { Async = true });

            while (await reader.ReadAsync())
            {
                if (reader.NodeType is not XmlNodeType.Element)
                    continue;

                if (reader.Name is not nameof(Manifest))
                    continue;

                f(s.Deserialize(reader) as Manifest ?? throw new XmlException("Unable to deserialize manifest!"));
            }
        }

        internal static async Task<int> Main(string[] args)
        {
            if (args is not [var prevPath, var currPath])
            {
                await Console.Error.WriteLineAsync("Usage: ModLinksScanner [CURRENT_FILE] [INCOMING_FILE]");
                return 2;
            }

            if (!File.Exists(prevPath))
            {
                await Console.Error.WriteLineAsync($"Unable to access previous XML file {prevPath}! Does it exist?");
                return 2;
            }

            if (!File.Exists(currPath))
            {
                await Console.Error.WriteLineAsync($"Unable to access new XML file {currPath}! Does it exist?");
                return 2;
            }

            var serializer = new XmlSerializer(typeof(Manifest));

            Dictionary<string, Links> prev = new();

            await ReadManifests(
                prevPath,
                serializer,
                m => prev.Add(m.Name, m.Links)
            );

            List<Task<bool>> checks = [];

            await ReadManifests(
                currPath,
                serializer,
                m =>
                {
                    // Check the manifest if it either wasn't present before *or* its contents changed.
                    if (!prev.TryGetValue(m.Name, out Links? links) || links != m.Links)
                        checks.Add(CheckSingleSha(m));
                }
            );

            var res = await Task.WhenAll(checks);

            // If they're not all correct, error.
            return !res.All(x => x) ? 1 : 0;
        }
    }
}