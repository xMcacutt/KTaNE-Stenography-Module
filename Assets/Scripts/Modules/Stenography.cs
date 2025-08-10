using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using UnityEngine;
using Random = System.Random;

namespace KModkit.Modules
{
    public class StenoData
    {
        public string Word { get; set; }
        public string Stroke { get; set; }
    }
    
    public class Stenography : Module
    {
        public TextAsset stenoDataJson;
        public Dictionary<string, string> StenoDictionary;
        public List<StenoButton> stenoButtons = new List<StenoButton>();
        public KMSelectable submitButton;
        public TextMesh text;
        public string fixWord = "";
        public string keyWord = "";
        public string[] words;
        public Material toggledButtonMat;
        public Material defaultButtonMat;
        public GameObject[] covers;
        public StenoButton starButton;
        private Random Random = new Random();
        
        private readonly string[] _wordTable =
        {
            "FEELS", "WANED", "MOUND", "GRIND", "PORTS", "AIMED", "MEALS", "FOUND",
            "JOINT", "CLIMB", "HOARD", "VINYL", "PLUME", "AWFUL", "PAGES", "BRING",
            "CLAIM", "TWINE", "RHYME", "NUKES", "MINES", "LOUSE", "BOOKS", "WEIRD",
            "VEINS", "LINES", "GLEAM", "QUOTE", "DANCE", "RULES", "WURST", "BRICK",
            "RIFLE", "SLOPE", "DRONE", "SWIPE", "NAILS", "LIMBS", "JEWEL", "TRITE",
            "VEERS", "KNIFE", "GLUED", "CURSE", "QUILT", "KILLS", "KEEPS", "NAMES",
            "FRIED", "QUITE", "HINGE", "HENCH", "SWOON", "TUNES", "JOINS", "BLIND",
            "SHORT", "GLOVE", "ROPED", "URGED", "WAIST", "SIGNS", "BLOWN", "OILED"
        };

        private int _submissionStage = 0;
        private float _firstSubmissionTime = -1f;
        
        protected override void ModuleStart()
        {
            var data = JsonConvert.DeserializeObject<List<StenoData>>(stenoDataJson.text);
            StenoDictionary = data.ToDictionary(entry => entry.Word, entry => entry.Stroke);
            GenerateWords();
            text.text = keyWord;
            
            foreach (var button in stenoButtons)
            {
                var selectable = button.GetComponent<KMSelectable>();
                selectable.OnInteract += () =>
                {
                    selectable.AddInteractionPunch();
                    audio.PlayGameSoundAtTransform(KMSoundOverride.SoundEffect.ButtonPress, button.transform);
                    if (button.Letter == "*")
                    {
                        var s = (int)Math.Floor(GetComponent<KMBombInfo>().GetTime()) % 10;
                        if (s != (_moduleIdCounter - 1) % 10)
                        {
                            module.HandleStrike();
                            $"Strike! Pressed * button at incorrect time. Seconds digit at press: {s}. Correct press time {(_moduleIdCounter - 1) % 10}".Log(this);
                            return false;
                        }

                        foreach (var other in stenoButtons.Where(b => b.Letter != "*" && b.Toggled))
                        {
                            other.Toggled = false;
                            other.transform.localPosition += new Vector3(0, 0.003f, 0);
                            audio.PlaySoundAtTransform("steno-key-release-" + Random.Next(1, 4), other.transform);
                            other.GetComponent<MeshRenderer>().material = defaultButtonMat;
                            foreach (var cover in covers)
                                cover.gameObject.SetActive(true);
                        }
                        button.Toggled = !button.Toggled;
                        button.transform.localPosition += button.Toggled ? new Vector3(0, -0.003f, 0) : new Vector3(0, 0.003f, 0);
                        audio.PlaySoundAtTransform((button.Toggled ? "steno-key-release-" : "steno-key-press-") + Random.Next(1, 4), button.transform);
                        button.GetComponent<MeshRenderer>().material = button.Toggled ? toggledButtonMat : defaultButtonMat;
                        return false;
                    }

                    button.Toggled = !button.Toggled;
                    if (starButton.Toggled)
                    {
                        var wordSections = GetWordSections(StenoDictionary[fixWord]);
                        if (!wordSections[(int)button.type].Contains(button.Letter))
                        {
                            module.HandleStrike();
                            $"Strike! Pressed {button.type} {button.Letter} button as part of fix word {fixWord} which does not contain this letter in its stroke. Correct stroke: {StenoDictionary[fixWord]}.".Log(this);
                            button.Toggled = false;
                            return false;
                        }
                        var stroke = stenoButtons.Where(b => b.Toggled && b.type == button.type).Select(b => b.Letter).Join("");
                        if (stroke.OrderBy(x => x).SequenceEqual(wordSections[(int)button.type].OrderBy(x => x)))
                            covers[(int)button.type].gameObject.SetActive(false);
                    }
                    button.transform.localPosition += button.Toggled ? new Vector3(0, -0.003f, 0) : new Vector3(0, 0.003f, 0);
                    audio.PlaySoundAtTransform((button.Toggled ? "steno-key-release-" : "steno-key-press-") + Random.Next(1, 4), button.transform);
                    button.GetComponent<MeshRenderer>().material = button.Toggled ? toggledButtonMat : defaultButtonMat;
                    return false;
                };
            }
            submitButton.OnInteract += () =>
            {
                var result = CheckMatch();
                foreach (var button in stenoButtons)
                    if (button.Toggled)
                        button.gameObject.GetComponent<KMSelectable>().OnInteract();
                if (result)
                    _firstSubmissionTime = Time.time;
                return false;
            };
        }

        void Update()
        {
            if (_isSolved || !(_firstSubmissionTime > 0) || !(Time.time - _firstSubmissionTime > 10f)) 
                return;
            _firstSubmissionTime = -1;
            module.HandleStrike();
            $"Strike! The court was displeased with your speed. The module resets.".Log(this);
        }
        
        private void GenerateWords()
        {
            foreach (var cover in covers)
                cover.gameObject.SetActive(true);
            var digits = bomb.GetSerialNumberNumbers();
            var fixIndex = !digits.Any() ? 0 : digits.Aggregate(1, (acc, d) => acc * d) % 64;
            fixWord = _wordTable[fixIndex];
            keyWord = _wordTable.PickRandom();
            var batteries = bomb.GetBatteryCount();
            var holders = bomb.GetBatteryHolderCount();
            var stepRight = batteries % 7 + 1;
            var stepDown = holders % 7 + 1;
            
            var keyIndex = Array.IndexOf(_wordTable, keyWord);
            var row1 = keyIndex / 8;
            var col1 = keyIndex % 8;
            var row2 = (row1 + stepDown) % 8;
            var col2 = (col1 + stepRight) % 8;
            var input1Index = row2 * 8 + col2;
            var row3 = row2;
            var col3 = col2;
            int i = 0;
            while (true)
            {
                if (i >= stepRight)
                    break;
                col3++;
                col3 %= 8;
                var index = row3 * 8 + col3;
                while (keyIndex == index || input1Index == index)
                {
                    col3++;
                    col3 %= 8;
                    index = row3 * 8 + col3;
                }
                i++;
            }
            i = 0;
            while (true)
            {
                if (i >= stepDown)
                    break;
                row3++;
                row3 %= 8;
                var index = row3 * 8 + col3;
                while (keyIndex == index || input1Index == index)
                {
                    row3++;
                    row3 %= 8;
                    index = row3 * 8 + col3;
                }
                i++;
            }
            var input2Index = row3 * 8 + col3;
            words = new[] { keyWord, _wordTable[input1Index], _wordTable[input2Index] };
        }

        private string[] GetWordSections(string word)
        {
            var match = Regex.Match(word, @"^([^AEIOU]*)([AEIOU]+)([^AEIOU]*)$");
            return new [] { match.Groups[1].Value, match.Groups[2].Value, match.Groups[3].Value };
        }
        
        private bool CheckMatch()
        {
            var word = words[_submissionStage];
            var match = GetWordSections(StenoDictionary[word]);
            var inputStart = stenoButtons.Where(b => b.Toggled && b.type == StenoButtonType.Left).Select(b => b.Letter).Join("");
            var inputEnd = stenoButtons.Where(b => b.Toggled && b.type == StenoButtonType.Right).Select(b => b.Letter).Join("");
            var inputVowels = stenoButtons.Where(b => b.Toggled && b.type == StenoButtonType.Vowel).Select(b => b.Letter).Join("");
            var startsMatch = inputStart.OrderBy(x => x).SequenceEqual(match[0].OrderBy(x => x));
            var vowelsMatch = inputVowels.OrderBy(x => x).SequenceEqual(match[1].OrderBy(x => x));
            var endsMatch = inputEnd.OrderBy(x => x).SequenceEqual(match[2].OrderBy(x => x));
            if (!startsMatch || !vowelsMatch || !endsMatch)
            {
                module.HandleStrike();
                $"Strike! For word: {word} Submitted Keys: {inputStart + inputVowels + inputEnd} Correct Keys {StenoDictionary[word]}".Log(this);
                return false;
            }
            _submissionStage++; 
            $"Correct! Submitted {StenoDictionary[word]} for word {word}".Log(this);
            if (_submissionStage == 3)
            {
                module.HandlePass();
                _isSolved = true;
            }
            return true;
        }
    }
}