using System.Diagnostics;
using MeltySynth;
using NAudio.Wave;
using WhereWindsMeetMidiPlayer.Infrastructure;

namespace WhereWindsMeetMidiPlayer.Services.Audio;

/// <summary>
/// SoundFont-based software synth (MeltySynth + GeneralUser GS) for chart and monitor playback.
/// Only Practice uses it, so the 31 MB SoundFont is loaded on a background thread the first time
/// the engine is activated, and the audio device is paused whenever it is not needed: playing
/// into a game costs neither the memory nor a permanently running audio thread.
/// </summary>
public sealed class MidiSoundEngine : ISampleProvider, IDisposable
{
    private const int SampleRate = 44100;
    private const int MelodicChannel = 0;
    private const float SoundFontHeadroom = 0.58f;

    private readonly object _gate = new();
    private readonly string? _soundFontPath;
    private Synthesizer? _synth;
    private WaveOutEvent? _output;
    private Task? _loadTask;
    private bool _active;
    private bool _loadFailed;
    private float[] _left = [];
    private float[] _right = [];
    private readonly List<ScheduledNoteOff> _scheduledOffs = new();
    private float _masterVolume = 0.85f;
    private bool _disposed;

    public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(SampleRate, 2);

    /// <summary>True when the SoundFont is present; the synth itself loads on first activation.</summary>
    public bool IsAvailable => _soundFontPath is not null && !_loadFailed;

    public MidiSoundEngine()
    {
        _soundFontPath = ResolveSoundFontPath();
        if (_soundFontPath is null)
        {
            AppPaths.WriteDiagnosticLog(
                "midi-sound-engine-init",
                new FileNotFoundException("GeneralUser GS SoundFont not found under Assets\\Sounds."));
        }
    }

    /// <summary>
    /// Turns the synth on (loading it in the background the first time) or pauses its audio
    /// device. Notes sent before the load finishes are dropped, so activate it ahead of use.
    /// </summary>
    public void SetActive(bool active)
    {
        lock (_gate)
        {
            _active = active;
            if (_disposed || !IsAvailable)
                return;

            if (_output is null)
            {
                if (active)
                    _loadTask ??= Task.Run(Load);
                return;
            }

            try
            {
                if (active)
                {
                    _output.Play();
                }
                else
                {
                    _scheduledOffs.Clear();
                    _synth?.NoteOffAll(immediate: true);
                    _output.Pause();
                }
            }
            catch (Exception ex)
            {
                AppPaths.WriteDiagnosticLog("midi-sound-engine-activate", ex);
            }
        }
    }

    private void Load()
    {
        try
        {
            var settings = new SynthesizerSettings(SampleRate)
            {
                MaximumPolyphony = 64,
                EnableReverbAndChorus = true
            };

            var synth = new Synthesizer(_soundFontPath!, settings);
            InitializePrograms(synth);
            var output = new WaveOutEvent { DesiredLatency = 120 };

            lock (_gate)
            {
                if (_disposed)
                {
                    output.Dispose();
                    return;
                }

                _left = new float[synth.BlockSize];
                _right = new float[synth.BlockSize];
                _synth = synth;
                output.Init(this);
                _output = output;
                if (_active)
                    output.Play();
            }
        }
        catch (Exception ex)
        {
            AppPaths.WriteDiagnosticLog("midi-sound-engine-init", ex);
            _loadFailed = true;
        }
    }

    public void SetMasterVolume(float volume01) =>
        _masterVolume = Math.Clamp(volume01, 0f, 1f);

    public void NoteOn(int noteNumber, int velocity, long durationMs = 0)
    {
        if (_synth is null || noteNumber is < 0 or > 127)
            return;

        velocity = Math.Clamp(velocity, 1, 127);
        var releaseAt = durationMs > 0
            ? Stopwatch.GetTimestamp() + (long)(durationMs * Stopwatch.Frequency / 1000.0)
            : 0L;

        lock (_gate)
        {
            _synth.NoteOn(MelodicChannel, noteNumber, velocity);
            if (releaseAt > 0)
                _scheduledOffs.Add(new ScheduledNoteOff(noteNumber, releaseAt));
        }
    }

    public void NoteOff(int noteNumber)
    {
        if (_synth is null || noteNumber is < 0 or > 127)
            return;

        lock (_gate)
        {
            _synth.NoteOff(MelodicChannel, noteNumber);
            _scheduledOffs.RemoveAll(s => s.NoteNumber == noteNumber);
        }
    }

    public void AllNotesOff()
    {
        lock (_gate)
        {
            if (_synth is null)
                return;

            _scheduledOffs.Clear();
            _synth.NoteOffAll(immediate: false);
        }
    }

    public int Read(float[] buffer, int offset, int count)
    {
        if (_synth is null)
        {
            Array.Clear(buffer, offset, count);
            return count;
        }

        var frames = count / 2;
        var now = Stopwatch.GetTimestamp();
        var gain = _masterVolume * SoundFontHeadroom;

        lock (_gate)
        {
            ProcessScheduledNoteOffs(now);

            var written = 0;
            while (written < frames)
            {
                var blockFrames = Math.Min(_synth.BlockSize, frames - written);
                // Reused buffers: this runs several hundred times a second on the audio thread.
                var left = _left.AsSpan(0, blockFrames);
                var right = _right.AsSpan(0, blockFrames);
                _synth.Render(left, right);

                for (var i = 0; i < blockFrames; i++)
                {
                    var sampleIndex = offset + (written + i) * 2;
                    buffer[sampleIndex] = left[i] * gain;
                    buffer[sampleIndex + 1] = right[i] * gain;
                }

                written += blockFrames;
            }
        }

        return count;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        try
        {
            lock (_gate)
            {
                _scheduledOffs.Clear();
                if (_synth is not null)
                    _synth.NoteOffAll(immediate: true);
            }

            _output?.Stop();
            _output?.Dispose();
        }
        catch (Exception ex)
        {
            AppPaths.WriteDiagnosticLog("midi-sound-engine-dispose", ex);
        }
    }

    private static void InitializePrograms(Synthesizer synth)
    {
        synth.Reset();
        for (var channel = 0; channel < 16; channel++)
        {
            if (channel == synth.PercussionChannel)
                continue;

            // GM acoustic grand piano (program 0).
            synth.ProcessMidiMessage(channel, 0xC0, 0, 0);
            synth.ProcessMidiMessage(channel, 0xB0, 7, 110);
        }
    }

    private void ProcessScheduledNoteOffs(long now)
    {
        if (_synth is null)
            return;

        for (var i = _scheduledOffs.Count - 1; i >= 0; i--)
        {
            if (now < _scheduledOffs[i].ReleaseAtTimestamp)
                continue;

            _synth.NoteOff(MelodicChannel, _scheduledOffs[i].NoteNumber);
            _scheduledOffs.RemoveAt(i);
        }
    }

    private static string? ResolveSoundFontPath()
    {
        var baseDir = AppContext.BaseDirectory;
        var candidates = new[]
        {
            Path.Combine(baseDir, "Assets", "Sounds", "GeneralUser-GS.sf2"),
            Path.Combine(baseDir, "Assets", "Sounds", "GeneralUser.sf2")
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        return null;
    }

    private sealed record ScheduledNoteOff(int NoteNumber, long ReleaseAtTimestamp);
}
