using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using NAudio.Wave;

namespace CatFishGame
{
    /// <summary>
    /// Менеджер звуков на базе NAudio. В отличие от System.Media.SoundPlayer,
    /// NAudio умеет микшировать несколько источников: фоновая музыка и короткие
    /// SFX (шаги, рыбка, дверь) играют ОДНОВРЕМЕННО и не прерывают друг друга.
    ///
    /// Архитектура:
    ///  - Фоновая музыка: один WaveOutEvent + LoopStream (зацикливающий
    ///    WaveStream). Играет бесконечно, пока не вызвать StopMusic().
    ///  - SFX: каждый Play() создаёт новый WaveOutEvent + WaveFileReader,
    ///    играет один раз, по событию PlaybackStopped освобождает ресурсы.
    ///    Это позволяет накладывать несколько SFX друг на друга.
    ///
    /// WAV-файлы загружаются из папки Sounds/ рядом с .exe или из встроенных
    /// ресурсов (см. .csproj — EmbeddedResource). Байты кэшируются, чтобы
    /// не читать файл при каждом SFX.
    /// </summary>
    public static class SoundManager
    {
        // Кэш сырых байтов WAV-файлов по имени (без расширения).
        private static readonly Dictionary<string, byte[]> _wavCache = new Dictionary<string, byte[]>();

        // Проигрыватель фоновой музыки. Один на всё приложение.
        private static WaveOutEvent _musicPlayer;
        private static WaveStream _musicStream;
        private static string _currentMusicName;

        /// <summary>
        /// Папка, где ищутся WAV-файлы. По умолчанию — Sounds рядом с исполняемым.
        /// </summary>
        public static string SoundsFolder { get; private set; } = DefaultSoundsFolder();

        /// <summary>Включены ли SFX (шаги, рыбка, дверь).</summary>
        public static bool SoundEnabled { get; set; } = true;

        /// <summary>Включена ли фоновая музыка.</summary>
        public static bool MusicEnabled { get; set; } = true;

        /// <summary>Громкость фоновой музыки: 0.0 (тишина) .. 1.0 (полная).</summary>
        public static float MusicVolume { get; set; } = 0.5f;

        /// <summary>Громкость SFX: 0.0 .. 1.0.</summary>
        public static float SfxVolume { get; set; } = 1.0f;

        /// <summary>
        /// Проиграть короткий звук (SFX) по имени без расширения.
        /// Несколько SFX могут играть одновременно — каждый вызов создаёт
        /// новый проигрыватель, который сам освободится после окончания.
        /// </summary>
        public static void Play(string name)
        {
            if (!SoundEnabled) return;
            if (string.IsNullOrEmpty(name)) return;

            byte[] data = GetWavData(name);
            if (data == null) return;

            try
            {
                // Новый MemoryStream для каждого проигрывания — нельзя
                // использовать один и тот же stream для нескольких SFX.
                var ms = new MemoryStream(data, writable: false);
                var reader = new WaveFileReader(ms);
                var output = new WaveOutEvent();

                // Громкость SFX
                output.Volume = SfxVolume;

                // Подписываемся на окончание воспроизведения, чтобы
                // освободить ресурсы (иначе будет утечка памяти и хендлов).
                output.PlaybackStopped += (s, e) =>
                {
                    try { output.Dispose(); } catch { }
                    try { reader.Dispose(); } catch { }
                    try { ms.Dispose(); } catch { }
                };

                output.Init(reader);
                output.Play();
            }
            catch
            {
                // Тихо игнорируем ошибки воспроизведения — звук не критичен.
            }
        }

        /// <summary>
        /// Запускает фоновую музыку зацикленно. Если уже играет та же мелодия —
        /// ничего не делает. Если другая — останавливает её и запускает новую.
        /// </summary>
        public static void PlayMusic(string name)
        {
            if (!MusicEnabled) return;
            if (string.IsNullOrEmpty(name)) return;

            // Не перезапускаем ту же самую музыку.
            if (_currentMusicName == name && _musicPlayer != null)
            {
                // Если по какой-то причине проигрыватель остановился —
                // перезапускаем.
                if (_musicPlayer.PlaybackState == PlaybackState.Stopped)
                {
                    try { _musicPlayer.Play(); } catch { }
                }
                return;
            }

            StopMusic();

            byte[] data = GetWavData(name);
            if (data == null) return;

            try
            {
                var ms = new MemoryStream(data, writable: false);
                var reader = new WaveFileReader(ms);
                // LoopStream зацикливает содержимое reader-а бесконечно.
                _musicStream = new LoopStream(reader);
                _musicPlayer = new WaveOutEvent();
                _musicPlayer.Volume = MusicVolume;
                _musicPlayer.Init(_musicStream);
                _musicPlayer.Play();
                _currentMusicName = name;
            }
            catch
            {
                // Тихо игнорируем ошибки — музыка не критична.
                try { _musicPlayer?.Dispose(); } catch { }
                try { _musicStream?.Dispose(); } catch { }
                _musicPlayer = null;
                _musicStream = null;
                _currentMusicName = null;
            }
        }

        /// <summary>
        /// Останавливает фоновую музыку (если играет). SFX не трогает.
        /// </summary>
        public static void StopMusic()
        {
            if (_musicPlayer != null)
            {
                try { _musicPlayer.Stop(); } catch { }
                try { _musicPlayer.Dispose(); } catch { }
                _musicPlayer = null;
            }
            if (_musicStream != null)
            {
                try { _musicStream.Dispose(); } catch { }
                _musicStream = null;
            }
            _currentMusicName = null;
        }

        /// <summary>Заменить папку звуков.</summary>
        public static void SetSoundsFolder(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите папку звуков.", nameof(path));
            StopMusic();
            _wavCache.Clear();
            SoundsFolder = path;
        }

        /// <summary>Сбросить кэш байтов WAV.</summary>
        public static void ClearCache()
        {
            StopMusic();
            _wavCache.Clear();
        }

        // ──────────────────────────────────────────────────────────────────

        /// <summary>
        /// Возвращает сырые байты WAV-файла по имени. Кэширует результат.
        /// </summary>
        private static byte[] GetWavData(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (_wavCache.TryGetValue(name, out var cached)) return cached;

            byte[] result = null;

            // 1) Внешний файл в папке Sounds.
            string externalPath = Path.Combine(SoundsFolder, name + ".wav");
            if (File.Exists(externalPath))
            {
                try { result = File.ReadAllBytes(externalPath); }
                catch { result = null; }
            }

            // 2) Встроенный ресурс.
            if (result == null)
            {
                result = LoadEmbeddedWav(name);
            }

            _wavCache[name] = result;
            return result;
        }

        private static string DefaultSoundsFolder()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            return Path.Combine(exeDir, "Sounds");
        }

        private static byte[] LoadEmbeddedWav(string name)
        {
            var asm = Assembly.GetExecutingAssembly();
            string[] candidates = new[]
            {
                "CatFishGame.Sounds." + name + ".wav",
                asm.GetName().Name + ".Sounds." + name + ".wav",
            };
            foreach (var resName in candidates)
            {
                try
                {
                    using (var stream = asm.GetManifestResourceStream(resName))
                    {
                        if (stream != null)
                        {
                            using (var ms = new MemoryStream())
                            {
                                stream.CopyTo(ms);
                                return ms.ToArray();
                            }
                        }
                    }
                }
                catch { /* пробуем следующий вариант */ }
            }
            return null;
        }
    }

    /// <summary>
    /// WaveStream, который зацикливает содержимое внутреннего потока
    /// бесконечно. Используется для фоновой музыки.
    /// Чтение никогда не возвращает 0 (что означало бы конец потока) —
    /// вместо этого позиция сбрасывается в начало.
    /// </summary>
    internal class LoopStream : WaveStream
    {
        private readonly WaveStream _source;
        private bool _disposed;

        public LoopStream(WaveStream source)
        {
            _source = source;
            EnableLooping = true;
        }

        public bool EnableLooping { get; set; }

        public override WaveFormat WaveFormat => _source.WaveFormat;

        public override long Length => _source.Length;

        public override long Position
        {
            get => _source.Position;
            set => _source.Position = value;
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int totalRead = 0;
            while (totalRead < count)
            {
                int read = _source.Read(buffer, offset + totalRead, count - totalRead);
                if (read == 0)
                {
                    if (!EnableLooping) break;
                    // Достигли конца — сбрасываем в начало для зацикливания.
                    _source.Position = 0;
                    // Защита от бесконечного цикла, если файл пустой.
                    if (_source.Length == 0) break;
                }
                totalRead += read;
            }
            return totalRead;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed)
            {
                if (disposing)
                {
                    try { _source?.Dispose(); } catch { }
                }
                _disposed = true;
            }
            base.Dispose(disposing);
        }
    }
}
