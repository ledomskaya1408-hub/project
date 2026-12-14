using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;

namespace CatFishGame
{
    /// <summary>
    /// Менеджер ассетов. Загружает PNG-изображения из папки Assets рядом с .exe
    /// (или из встроенных ресурсов) и кэширует их. Если PNG для имени не найден —
    /// Get() вернёт null, и вызывающий код откатывается на процедурную отрисовку.
    ///
    /// Поддерживаются два режима:
    ///  1. Файлы в папке Assets рядом с исполняемым .exe (см. Assets/ в проекте).
    ///     Это позволяет игроку подменять картинки без перекомпиляции — достаточно
    ///     положить свой .png с тем же именем в папку Assets.
    ///  2. Встроенные ресурсы (EmbeddedResource) — PNG-файлы из папки Assets
    ///     компилируются внутрь .exe, чтобы игра работала даже без внешней папки.
    /// </summary>
    public static class AssetManager
    {
        // Кэш загруженных изображений по имени (без расширения).
        private static readonly Dictionary<string, Bitmap> _cache = new Dictionary<string, Bitmap>();

        /// <summary>
        /// Папка, где ищутся PNG-файлы. По умолчанию — Assets рядом с исполняемым.
        /// Можно изменить через SetAssetsFolder() в Program.cs при необходимости.
        /// </summary>
        public static string AssetsFolder { get; private set; } = DefaultAssetsFolder();

        /// <summary>Получить изображение по имени (без расширения). Если не найдено — null.</summary>
        /// <param name="name">Например, "cat_idle" → загружает cat_idle.png.</param>
        /// <returns>Bitmap или null, если файл не найден и в ресурсах нет.</returns>
        public static Bitmap Get(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;

            // Возвращаем из кэша, если уже загружали (включая null-результат).
            if (_cache.TryGetValue(name, out var cached)) return cached;

            Bitmap result = null;

            // 1) Пытаемся загрузить из внешней папки Assets.
            string externalPath = Path.Combine(AssetsFolder, name + ".png");
            if (File.Exists(externalPath))
            {
                try
                {
                    // Загружаем через FileStream + Clone, чтобы файл не оставался залочен.
                    using (var fs = new FileStream(externalPath, FileMode.Open, FileAccess.Read))
                    {
                        using var tmp = new Bitmap(fs);
                        result = CloneBitmap(tmp);
                    }
                }
                catch
                {
                    result = null;
                }
            }

            // 2) Если внешнего файла нет — ищем встроенный ресурс.
            if (result == null)
            {
                result = LoadEmbedded(name);
            }

            _cache[name] = result;
            return result;
        }

        /// <summary>
        /// Удобный хелпер для отрисовки: рисует изображение stretched в заданный
        /// прямоугольник, либо возвращает false, чтобы вызывающий код использовал
        /// процедурную отрисовку.
        /// </summary>
        public static bool TryDraw(Graphics g, string name, Rectangle bounds)
        {
            var bmp = Get(name);
            if (bmp == null) return false;
            g.DrawImage(bmp, bounds);
            return true;
        }

        /// <summary>
        /// То же самое, но с возможностью зеркального отражения по горизонтали
        /// (используется для котика, идущего влево, — у нас один спрайт).
        /// </summary>
        public static bool TryDraw(Graphics g, string name, Rectangle bounds, bool flipHorizontal)
        {
            var bmp = Get(name);
            if (bmp == null) return false;

            if (flipHorizontal)
            {
                // Рисуем зеркально: меняем координаты src на dst.
                g.DrawImage(bmp, new[] {
                    new Point(bounds.Right, bounds.Top),
                    new Point(bounds.Left, bounds.Top),
                    new Point(bounds.Right, bounds.Bottom)
                }, new Rectangle(0, 0, bmp.Width, bmp.Height), GraphicsUnit.Pixel);
            }
            else
            {
                g.DrawImage(bmp, bounds);
            }
            return true;
        }

        /// <summary>Заменить папку ассетов (вызывается в Program.cs при желании).</summary>
        public static void SetAssetsFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите папку ассетов.", nameof(path));
            ClearCache();
            AssetsFolder = path;
        }

        /// <summary>Сбросить кэш (если ассеты поменялись на диске во время работы).</summary>
        public static void ClearCache()
        {
            foreach (var bmp in _cache.Values)
                bmp?.Dispose();
            _cache.Clear();
        }

        // ──────────────────────────────────────────────────────────────────

        private static string DefaultAssetsFolder()
        {
            // Папка Assets рядом с .exe / .dll
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(exeDir, "Assets");
        }

        private static Bitmap LoadEmbedded(string name)
        {
            var asm = Assembly.GetExecutingAssembly();
            // Имя ресурса: "<DefaultNamespace>.Assets.<name>.png"
            // DefaultNamespace задаётся в .csproj как <RootNamespace>.
            string[] candidates = new[]
            {
                "CatFishGame.Assets." + name + ".png",
                asm.GetName().Name + ".Assets." + name + ".png",
            };
            foreach (var resName in candidates)
            {
                try
                {
                    using (var stream = asm.GetManifestResourceStream(resName))
                    {
                        if (stream != null)
                        {
                            using var tmp = new Bitmap(stream);
                            var clone = CloneBitmap(tmp);
                                return clone;
                        }
                    }
                }
                catch { /* пробуем следующий вариант */ }
            }
            return null;
        }

        /// <summary>Клонирует Bitmap, отвязывая его от исходного потока/файла.</summary>
        private static Bitmap CloneBitmap(Bitmap src)
        {
            var copy = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(copy))
            {
                g.DrawImage(src, 0, 0, src.Width, src.Height);
            }
            return copy;
        }
    }
}
