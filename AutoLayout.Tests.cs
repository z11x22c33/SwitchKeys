using System;

namespace AutoLayout
{
    internal static class TestRunner
    {
        private static int failures;
        private static void Expect(string expected, string actual, string name)
        {
            if (expected == actual) Console.WriteLine("PASS " + name);
            else { failures++; Console.WriteLine("FAIL " + name + ": expected '" + expected + "', got '" + actual + "'"); }
        }

        public static void Main()
        {
            Expect("привет", LayoutConverter.Convert("ghbdtn"), "English to Russian");
            Expect("hello", LayoutConverter.Convert("руддщ"), "Russian to English");
            Expect("ПРИВЕТ", LayoutConverter.Convert("GHBDTN"), "Uppercase");
            Expect("Привет", LayoutConverter.Convert("Ghbdtn"), "Capitalized");
            Expect("руддщ", LayoutConverter.Convert("hello"), "Reverse candidate");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ghbdtn", "привет").ToString(), "Known wrong layout");
            Expect("False", LanguageGuesser.IsLikelyWrongLayout("github", LayoutConverter.Convert("github")).ToString(), "Unknown word not replaced");
            Expect("False", LayoutConverter.IsConvertible("hello123").ToString(), "Digits excluded from word buffer");
            Expect("Russian", LayoutConverter.TargetLayoutForReplacement("ghbdtn").ToString(), "English source switches to Russian");
            Expect("English", LayoutConverter.TargetLayoutForReplacement("руддщ").ToString(), "Russian source switches to English");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("нщг", "you").ToString(), "Wrong layout you");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("вщ", "do").ToString(), "Wrong layout do");
            Expect("нужно", LayoutConverter.Convert("ye;yj"), "Semicolon key converts to Russian letter");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ns", "ты").ToString(), "Wrong layout ty");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("z", "я").ToString(), "Wrong layout ya");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("vs", "мы").ToString(), "Wrong layout my");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("jy", "он").ToString(), "Wrong layout on");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("jyb", "они").ToString(), "Wrong layout oni");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ye;yj", "нужно").ToString(), "Wrong layout nuzhno");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("фыл", "ask").ToString(), "Wrong layout ask");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ьу", "me").ToString(), "Wrong layout me");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("фищге", "about").ToString(), "Wrong layout about");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ершы", "this").ToString(), "Wrong layout this");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("cghjcb", "спроси").ToString(), "Wrong layout sprosi");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("vtyz", "меня").ToString(), "Wrong layout menya");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ghj", "про").ToString(), "Wrong layout pro");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("мщсфд", "vocal").ToString(), "Wrong layout vocal");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("еуьз", "temp").ToString(), "Wrong layout temp");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("дуыыщт", "lesson").ToString(), "Wrong layout lesson");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("ehjr", "урок").ToString(), "Wrong layout urok");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("пщщпду", "google").ToString(), "Wrong layout google");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout("gfrtn", "пакет").ToString(), "Wrong layout paket");
            Expect("gfrtn", LayoutConverter.Convert(LayoutConverter.Convert("gfrtn")), "Repeated hotkey restores source word");
            Expect("English", LayoutConverter.TargetLayoutForReplacement(LayoutConverter.Convert("gfrtn")).ToString(), "Repeated hotkey restores English layout");
            Expect("True", LanguageGuesser.ContainsWord("пакет").ToString(), "Built-in dictionary word is known");
            Expect("False", LanguageGuesser.ContainsWord("несуществующееслово").ToString(), "Unknown word can be offered for saving");
            Expect("True", LanguageGuesser.ContainsWord("кринж").ToString(), "Russian slang dictionary");
            Expect("True", LanguageGuesser.ContainsWord("docker").ToString(), "English IT dictionary");
            Expect("True", LanguageGuesser.IsLikelyWrongLayout(LayoutConverter.Convert("docker"), "docker").ToString(), "IT term is auto-detected");
            Expect("False", LanguageGuesser.IsLikelyWrongLayout("here", "руку").ToString(), "Ambiguous English word is preserved");
            Expect("False", LanguageGuesser.IsLikelyWrongLayout("руку", "here").ToString(), "Ambiguous Russian word is preserved");
            Environment.ExitCode = failures == 0 ? 0 : 1;
        }
    }
}
