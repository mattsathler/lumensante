using System;
using System.IO;
using System.Text;

namespace lumen_sante.Gameplay
{
    // The only component that knows the former per-hospital storage tree.
    internal static class CentralDataMigration
    {
        internal static string Import(string root, string relativePath, Func<string, string> validateAndConvert,
            Action<string> log)
        {
            if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(relativePath) ||
                Path.IsPathRooted(relativePath) || relativePath.Contains(".."))
                throw new ArgumentException("Caminho de migração inválido.");
            string destination = Path.Combine(root, relativePath);
            string marker = destination + ".single-hospital";
            string source = Path.Combine(root, "Hospitals", "central-los-santos", relativePath);
            if (File.Exists(marker) || !File.Exists(source)) return destination;

            var info = new FileInfo(source);
            if (info.Length <= 0 || info.Length > 16 * 1024 * 1024)
                throw new InvalidDataException("Arquivo do Central inválido; migração não publicada: " + source);
            string payload = validateAndConvert(File.ReadAllText(source, Encoding.UTF8));
            if (payload == null) throw new InvalidDataException("Dados inválidos na migração do Central: " + source);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string temporary = destination + ".migration." + Guid.NewGuid().ToString("N") + ".tmp";
            string markerTemporary = temporary + ".complete";
            try
            {
                // Repeating after a crash between publication and marker creation is harmless.
                if (!File.Exists(destination) || File.ReadAllText(destination, Encoding.UTF8) != payload)
                {
                    File.WriteAllText(temporary, payload, new UTF8Encoding(false));
                    if (File.Exists(destination))
                    {
                        string backup = destination + ".pre-single-hospital." + Guid.NewGuid().ToString("N") + ".bak";
                        File.Replace(temporary, destination, backup);
                        log?.Invoke("Migração do Central: destino anterior preservado em " + backup);
                    }
                    else File.Move(temporary, destination);
                }
                File.WriteAllText(markerTemporary, "Central importado; fonte preservada: " + source, new UTF8Encoding(false));
                File.Move(markerTemporary, marker);
                log?.Invoke("Migração Single Hospital concluída: " + destination + ". Fonte preservada: " + source);
                return destination;
            }
            finally
            {
                if (File.Exists(temporary)) File.Delete(temporary);
                if (File.Exists(markerTemporary)) File.Delete(markerTemporary);
            }
        }
    }
}
