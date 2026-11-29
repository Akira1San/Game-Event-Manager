using System;
using System.Collections.Generic;
using FlaxEngine;

namespace Game
{
    public static partial class FlaxActions
    {
        private static void PlaySound(EventContext context, ActionSpec spec)
        {
            if (string.IsNullOrEmpty(spec.Thing))
            {
                WarnOnce("\u201Cplay sound\u201D needs a clip name, like \u201Cplay sound \"shot\"\u201D.");
                return;
            }

            var clip = LoadAudioClip(spec.Thing);
            if (clip == null)
            {
                WarnOnce($"Could not load sound clip \u201C{spec.Thing}\u201D. Imported clips: {AvailableSoundNames()}.");
                return;
            }

            var me = context.Me as Actor;
            // `play sound "shot" at Enemy`: a positional source parented to that actor, so it
            // follows it and attenuates with distance (Task 31 Part D). Flax only attenuates a
            // clip imported as a 3D sound, so a 2D clip plays the same at any distance.
            Actor at = null;
            if (!string.IsNullOrEmpty(spec.To))
            {
                at = ResolveThing(context, spec.To) as Actor;
                if (at == null)
                    WarnOnce($"I couldn't find \u201C{spec.To}\u201D to play \u201C{spec.Thing}\u201D at — playing it on \u201C{me?.Name}\u201D instead.");
            }

            var audio = new AudioSource
            {
                HideFlags = HideFlags.DontSave,
                Volume = (float)context.Runtime.Audio.EffectiveSoundVolume,
                Clip = clip,
                AllowSpatialization = at != null,
                MinDistance = SpatialMinDistance,
                Position = me != null ? me.Position : Vector3.Zero,
            };
            Level.SpawnActor(audio);
            if (at != null)
            {
                audio.Parent = at;
                audio.LocalPosition = Vector3.Zero;
            }
            audio.Play();
            ActiveSounds.Add((me, audio));
            FlaxEngine.Object.Destroy(audio, clip.Length);
            // The clip is a world event too, so `when me hears "shot" by 12` can answer it.
            EmitSound(AssetNames.Key(spec.Thing), audio.Position, me);
        }

        /// <summary>
        /// The audio tick (Task 31): keeps the volume globals and <see cref="AudioMix"/> in step,
        /// advances fades and ducks, resumes the track after a scene change, and applies the three
        /// volume groups to every source this bridge owns.
        /// </summary>
        private static void StepAudio(float deltaTime)
        {
            var runtime = EventsManager.Instance?.Runtime;
            if (runtime == null)
                return;
            AudioMix mix = runtime.Audio;
            EventVariables variables = runtime.Variables;

            // `set master volume` / `set sound volume` write the globals, and a sheet or a
            // settings slider may write them directly, so the globals win each tick.
            if (variables.HasGlobal(AudioMix.MasterVariable))
                mix.SetMasterVolume(variables.GetGlobal(AudioMix.MasterVariable).AsNumber());
            if (variables.HasGlobal(AudioMix.SoundVariable))
                mix.SetSoundVolume(variables.GetGlobal(AudioMix.SoundVariable).AsNumber());
            if (variables.HasGlobal(AudioMix.MusicVariable))
            {
                double authored = variables.GetGlobal(AudioMix.MusicVariable).AsNumber();
                if (Math.Abs(authored - MusicGlobalSeen) > 0.0001)
                    mix.SetMusicVolume(authored);
            }

            mix.Update(deltaTime);
            // A fade writes its own level back out, so `bind` follows the ramp and the next tick
            // does not mistake our own write for an authored change.
            variables.SetGlobal(AudioMix.MusicVariable, ValueBox.OfNumber(mix.Music));
            MusicGlobalSeen = mix.Music;

            // A scene change destroys the music actor; the mix remembers the track and the
            // playhead, so the soundtrack carries on instead of stopping at the level load.
            if (mix.Playing && (MusicSource == null || MusicSource.Scene == null))
                ResumeMusic(mix);

            if (MusicSource != null && MusicSource.Scene != null)
            {
                if (MusicSource.State == AudioSource.States.Playing)
                {
                    MusicWasPlaying = true;
                }
                else if (MusicWasPlaying)
                {
                    // A non-looping track reached its end: `when music ends`.
                    MusicWasPlaying = false;
                    mix.Playing = false;
                    string track = mix.Track;
                    StopMusicSource();
                    runtime.RaisePushAll(new PushSignal { Kind = TriggerKind.MusicEnd, Name = track });
                    mix.Track = "";
                }
                else if (MusicSource != null)
                {
                    mix.Playhead = MusicSource.Time;
                }
            }

            if (MusicSource != null && MusicSource.Scene != null)
            {
                mix.Playhead = MusicSource.Time;
                MusicSource.Volume = (float)mix.EffectiveMusicVolume;
            }
            float soundVolume = (float)mix.EffectiveSoundVolume;
            foreach (var (_, source) in ActiveSounds)
                if (source != null && source.Scene != null)
                    source.Volume = soundVolume;
        }

        /// <summary>
        /// `play music "x"` / `loop music "x"` (one track at a time, Task 31 Part A), plus the
        /// list form `play music random from "a, b, c"` — one clip is rolled when the line runs,
        /// so a level can pick its own track without an if-block per track.
        /// </summary>
        private static void StartMusic(EventContext context, ActionSpec spec, bool loop)
        {
            string clipName = spec.Thing;
            if (spec.Choices.Count > 0)
                clipName = AudioMix.PickChoice(spec.Choices, Rng.NextDouble());
            if (string.IsNullOrEmpty(clipName))
            {
                WarnOnce("\u201Cplay music\u201D needs a clip name, like \u201Cplay music \"level1\"\u201D, or a list: \u201Cplay music random from \"level1, level2\"\u201D.");
                return;
            }
            AudioMix mix = context.Runtime.Audio;
            string key = AssetNames.Key(clipName);
            // The same track already running is left alone, so a `when scene starts` line that
            // re-runs after a hot reload never restarts the song from the top.
            if (mix.Playing && mix.TrackLooping == loop &&
                string.Equals(AssetNames.Key(mix.Track), key, StringComparison.OrdinalIgnoreCase) &&
                MusicSource != null && MusicSource.Scene != null)
                return;

            var clip = LoadAudioClip(clipName);
            if (clip == null)
            {
                // The rolled name is the one reported, so a typo in a list is easy to spot.
                WarnOnce($"Could not load music \u201C{clipName}\u201D. Imported clips: {AvailableSoundNames()}.");
                return;
            }

            SpawnMusicSource(clip, loop, 0);
            // A new track owns the player: this also fades it in when the previous music was
            // faded out, which is the menu -> level hand-off with no extra line.
            mix.StartMusic(clipName, loop);
            context.Runtime.Variables.SetGlobal(AudioMix.MusicVariable, ValueBox.OfNumber(mix.Music));
            MusicGlobalSeen = mix.Music;
        }

        /// <summary>Starts the one music source, replacing any previous track.</summary>
        private static void SpawnMusicSource(AudioClip clip, bool loop, double startAt)
        {
            StopMusicSource();
            var source = new AudioSource
            {
                HideFlags = HideFlags.DontSave,
                Clip = clip,
                IsLooping = loop,
                AllowSpatialization = false,
                Volume = 1,
            };
            Level.SpawnActor(source);
            if (startAt > 0.01)
                source.Time = (float)startAt;
            source.Play();
            MusicSource = source;
            MusicWasPlaying = true;
        }

        /// <summary>Re-creates the music source after a scene change, resuming the playhead.</summary>
        private static void ResumeMusic(AudioMix mix)
        {
            var clip = LoadAudioClip(mix.Track);
            if (clip == null)
            {
                WarnOnce($"Could not resume music \u201C{mix.Track}\u201D after a scene change. Imported clips: {AvailableSoundNames()}.");
                mix.Playing = false;
                return;
            }
            SpawnMusicSource(clip, mix.TrackLooping, mix.Playhead);
        }

        private static void StopMusicSource()
        {
            if (MusicSource == null)
                return;
            MusicSource.Stop();
            FlaxEngine.Object.Destroy(MusicSource);
            MusicSource = null;
            MusicWasPlaying = false;
        }

        /// <summary>
        /// Plays one dialogue voice-over (Task 50 Part C). One channel: the clip that was playing
        /// stops first, so two speakers can never talk over each other. The name resolves through
        /// the same index as <c>play sound</c> (folder, extension and case ignored), and the source
        /// plays flat — a narrator speaks over the scene, not from a body in it.
        /// </summary>
        public static void PlayVoice(EventContext context, string clipName)
        {
            StopVoice();
            var clip = LoadAudioClip(clipName);
            if (clip == null)
            {
                WarnOnce($"Could not load voice-over clip \u201C{clipName}\u201D. Imported clips: {AvailableSoundNames()}.");
                return;
            }
            var source = new AudioSource
            {
                HideFlags = HideFlags.DontSave,
                Clip = clip,
                AllowSpatialization = false,
                Volume = (float)(context?.Runtime?.Audio.EffectiveSoundVolume ?? 1),
            };
            Level.SpawnActor(source);
            source.Play();
            VoiceSource = source;
            // A voice line is a world event too, so `me hears` can answer it.
            EmitSound(AssetNames.Key(clipName), source.Position, context?.Me as Actor);
        }

        /// <summary>Stops the dialogue voice-over source: a skip, `clear dialogue` or the close
        /// (Task 50 Part C). Nothing playing is not an error.</summary>
        public static void StopVoice()
        {
            if (VoiceSource == null)
                return;
            if (VoiceSource.Scene != null)
            {
                VoiceSource.Stop();
                FlaxEngine.Object.Destroy(VoiceSource);
            }
            VoiceSource = null;
        }

        /// <summary>
        /// Puts a sound on the event bus for `when me hears` / `me hears` (Task 16 Part B).
        /// <paramref name="source"/> is the actor the noise came from — it becomes `other` in the
        /// listening sheet — and may be null for a sound with no body.
        /// </summary>
        public static void EmitSound(string name, Vector3 position, Actor source, double radius = SoundBus.DefaultRadius)
        {
            EventsManager.Instance?.EmitSound(name, position, radius, source);
        }

        public static void PlayStepSound(EventContext context, string material, string clipName)
        {
            var clip = LoadAudioClip(clipName);
            if (clip == null)
            {
                WarnOnce($"Could not load step sound clip \"{clipName}\" for material \"{material}\". Imported clips: {AvailableSoundNames()}.");
                return;
            }

            var me = context.Me as Actor;
            var audio = new AudioSource
            {
                HideFlags = HideFlags.DontSave,
                Volume = (float)context.Runtime.Audio.EffectiveSoundVolume,
                Clip = clip,
                AllowSpatialization = false,
                Position = me != null ? me.Position : Vector3.Zero,
            };
            Level.SpawnActor(audio);
            audio.Play();
            ActiveSounds.Add((me, audio));
            FlaxEngine.Object.Destroy(audio, clip.Length);
        }

        /// <summary>
        /// Resolves a clip by name, ignoring folder and extension: "shot", "shot.wav" and
        /// "sounds/shot.flax" all find the same imported <see cref="AudioClip"/>.
        /// </summary>
        private static AudioClip LoadAudioClip(string name)
        {
            var index = SoundIndex();
            return index.TryGetValue(AssetNames.Key(name), out Guid id) ? Content.Load<AudioClip>(id) : null;
        }

        /// <summary>
        /// Clip key to asset id, built from the asset registry once per play session.
        /// Loading by id never probes paths, so a missing name cannot spam "Missing file" errors.
        /// </summary>
        private static Dictionary<string, Guid> SoundIndex()
        {
            if (SoundIndexCache != null)
                return SoundIndexCache;

            var index = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
            foreach (Guid id in Content.GetAllAssetsByType(typeof(AudioClip)))
            {
                if (!Content.GetAssetInfo(id, out AssetInfo info))
                    continue;
                string key = AssetNames.Key(info.Path);
                if (key.Length == 0 || index.ContainsKey(key))
                    continue;
                index[key] = id;
            }
            SoundIndexCache = index;
            return index;
        }

        private static string AvailableSoundNames()
        {
            var names = new List<string>(SoundIndex().Keys);
            if (names.Count == 0)
                return "(none)";
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(", ", names);
        }

    }
}
