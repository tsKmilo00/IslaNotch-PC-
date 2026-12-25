using System;
using System.Collections.Generic;
using System.Linq;
using System.Speech.Recognition;

namespace IslaFlotante
{
    public sealed class VoiceCommand
    {
        public string Action;
        public AppEntry App;
    }

    /// Reconocimiento de voz de Windows, sin Internet. El micrófono solo se usa mientras escucha.
    sealed class Voice
    {
        readonly Dictionary<string, VoiceCommand> phrases = new Dictionary<string, VoiceCommand>();
        SpeechRecognitionEngine engine;

        public bool Listening;
        /// Se llama al terminar: comando (o null) y seguridad entre 0 y 1.
        public Action<VoiceCommand, string, float> Finished;

        void Say(string action, params string[] options)
        {
            foreach (var option in options) phrases[option] = new VoiceCommand { Action = action };
        }

        public void Prepare()
        {
            if (engine != null) return;
            var recognizer = SpeechRecognitionEngine.InstalledRecognizers()
                .FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "es");
            if (recognizer == null)
                throw new InvalidOperationException("Falta el reconocimiento de voz en español de Windows.");

            foreach (var pair in Apps.Spoken())
            {
                var command = new VoiceCommand { Action = "abrir", App = pair.Value };
                phrases["abrir " + pair.Key] = command;
                phrases["abre " + pair.Key] = command;
            }
            foreach (var thing in new[] { "", " el equipo", " la computadora", " el computador", " el dispositivo", " el pc" })
            {
                Say("apagar", "apagar" + thing, "apaga" + thing);
                Say("reiniciar", "reiniciar" + thing, "reinicia" + thing);
                Say("bloquear", "bloquear" + thing, "bloquea" + thing);
            }
            Say("bloquear", "bloquear pantalla", "bloquea la pantalla");
            Say("cancelar", "cancelar", "cancela", "no");
            Say("pausa", "pausa", "pausar", "pausar música", "reproducir", "reproducir música", "continuar");
            Say("siguiente", "siguiente", "siguiente canción");
            Say("anterior", "anterior", "canción anterior");
            Say("masVolumen", "subir volumen", "sube el volumen");
            Say("menosVolumen", "bajar volumen", "baja el volumen");
            Say("silencio", "silenciar", "silencio");
            Say("masBrillo", "subir brillo", "sube el brillo");
            Say("menosBrillo", "bajar brillo", "baja el brillo");

            var builder = new GrammarBuilder(new Choices(phrases.Keys.ToArray()));
            builder.Culture = recognizer.Culture;
            var built = new SpeechRecognitionEngine(recognizer.Id);
            built.LoadGrammar(new Grammar(builder));
            built.InitialSilenceTimeout = TimeSpan.FromSeconds(6);
            built.EndSilenceTimeout = TimeSpan.FromMilliseconds(600);
            built.RecognizeCompleted += (s, e) =>
            {
                Listening = false;
                if (e.Cancelled) return;
                if (e.Error != null) Log.Write(e.Error);
                VoiceCommand command = null;
                if (e.Result != null) phrases.TryGetValue(e.Result.Text, out command);
                if (Finished != null)
                    Finished(command, e.Result == null ? "" : e.Result.Text, e.Result == null ? 0 : e.Result.Confidence);
            };
            engine = built;
        }

        public void Listen()
        {
            if (Listening) return;
            Prepare();
            engine.SetInputToDefaultAudioDevice();
            engine.RecognizeAsync(RecognizeMode.Single);
            Listening = true;
        }

        public void Cancel()
        {
            if (engine != null && Listening) engine.RecognizeAsyncCancel();
            Listening = false;
        }
    }
}
