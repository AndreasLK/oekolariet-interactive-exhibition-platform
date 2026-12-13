using System.Reflection;

namespace EditorService.Infrastructure.Resources
{
        /// <summary>Reads files that are embedded into an assembly at build time.</summary>
        public static class EmbeddedResourceReader
        {
                /// <summary>Reads the embedded resource <paramref name="resourceName"/> from <paramref name="assembly"/> into a byte array.</summary>
                /// <exception cref="InvalidOperationException">Thrown when the resource does not exist in the assembly.</exception>
                public static byte[] ReadBytes(Assembly assembly, string resourceName)
                {
                        using Stream? stream = assembly.GetManifestResourceStream(name: resourceName);

                        if (stream is null)
                        {
                                throw new InvalidOperationException(message: $"Embedded resource '{resourceName}' was not found in '{assembly.GetName().Name}'.");
                        }

                        using MemoryStream buffer = new();
                        stream.CopyTo(destination: buffer);

                        return buffer.ToArray();
                }
        }
}
