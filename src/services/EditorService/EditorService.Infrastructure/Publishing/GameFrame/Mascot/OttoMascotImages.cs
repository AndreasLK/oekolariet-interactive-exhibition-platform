using System.Collections.Concurrent;
using EditorService.Infrastructure.Resources;

namespace EditorService.Infrastructure.Publishing.GameFrame.Mascot
{
        /// <summary>
        /// Provides the Otto Odder GIFs as self-contained <c>data:image/gif;base64</c> URIs,
        /// so the kiosk can show them offline without fetching anything from ContentService.
        /// </summary>
        /// <remarks>
        /// Every GIF in <c>Mascot/Assets</c> is embedded as <c>Otto.{file name}</c> (see the csproj).
        /// To add a new animation: put the GIF in that folder and add a property like <see cref="Waving"/>.
        /// </remarks>
        public static class OttoMascotImages
        {
                private const string RESOURCE_PREFIX = "Otto.";
                private const string DATA_URI_PREFIX = "data:image/gif;base64,";

                private static readonly ConcurrentDictionary<string, string> CACHE = new();

                /// <summary>Otto waves hello on the start screen.</summary>
                public static string Waving => GetDataUri(fileName: "otto_waving.gif");

                /// <summary>Returns the embedded GIF as a data URI. Each GIF is read and encoded only once.</summary>
                private static string GetDataUri(string fileName)
                {
                        return CACHE.GetOrAdd(key: fileName, valueFactory: LoadDataUri);
                }

                /// <summary>Reads the embedded GIF and encodes it as a data URI.</summary>
                private static string LoadDataUri(string fileName)
                {
                        byte[] gifBytes = EmbeddedResourceReader.ReadBytes(
                                assembly: typeof(OttoMascotImages).Assembly,
                                resourceName: RESOURCE_PREFIX + fileName);

                        return DATA_URI_PREFIX + Convert.ToBase64String(inArray: gifBytes);
                }
        }
}
