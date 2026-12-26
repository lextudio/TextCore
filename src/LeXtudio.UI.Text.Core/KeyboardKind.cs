using System;

namespace LeXtudio.UI.Text.Core
{
    /// <summary>The keyboards that the systems have, of which each <see cref="CoreTextInputScope"/> gets one.</summary>
    internal enum KeyboardKind
    {
        /// <summary>Words, with suggestions and corrections.</summary>
        Text,

        /// <summary>Letters and signs that are not words: no suggestions.</summary>
        Plain,

        /// <summary>As <see cref="Plain"/>, and the keyboard must not learn it.</summary>
        Private,

        Search,
        Number,
        Digits,
        Phone,
        Email,
        Url,
        Password,
        PinDigits,
    }

    internal static class KeyboardKinds
    {
        public static KeyboardKind GetKeyboard(this CoreTextInputScope scope) => scope switch
        {
            CoreTextInputScope.Url => KeyboardKind.Url,
            CoreTextInputScope.EmailAddress or CoreTextInputScope.EmailUserName or
                CoreTextInputScope.EmailUserNameOrAddress => KeyboardKind.Email,
            CoreTextInputScope.TelephoneNumber or CoreTextInputScope.TelephoneCountryCode or
                CoreTextInputScope.TelephoneAreaCode or CoreTextInputScope.TelephoneLocalNumber => KeyboardKind.Phone,
            CoreTextInputScope.Number or CoreTextInputScope.NumberFullWidth or
                CoreTextInputScope.CurrencyAmount => KeyboardKind.Number,
            CoreTextInputScope.Digits or CoreTextInputScope.DateDay or CoreTextInputScope.DateMonth or
                CoreTextInputScope.DateYear or CoreTextInputScope.TimeHour or
                CoreTextInputScope.TimeMinuteOrSecond => KeyboardKind.Digits,
            CoreTextInputScope.Password or CoreTextInputScope.PinAlphanumeric => KeyboardKind.Password,
            CoreTextInputScope.PasswordNumeric or CoreTextInputScope.PinNumeric => KeyboardKind.PinDigits,
            CoreTextInputScope.Private => KeyboardKind.Private,
            CoreTextInputScope.Search or CoreTextInputScope.SearchIncremental => KeyboardKind.Search,
            // A number pad lacks the currency sign, the colon and the letters that these need.
            CoreTextInputScope.FilePath or CoreTextInputScope.FileName or CoreTextInputScope.UserName or
                CoreTextInputScope.AddressPostalCode or CoreTextInputScope.CurrencyAmountAndSymbol or
                CoreTextInputScope.Date or CoreTextInputScope.Time or CoreTextInputScope.SingleCharacter or
                CoreTextInputScope.AlphanumericHalfWidth or CoreTextInputScope.AlphanumericFullWidth or
                CoreTextInputScope.Formula or CoreTextInputScope.FormulaNumber => KeyboardKind.Plain,
            _ => KeyboardKind.Text,
        };

        /// <summary>Whether nobody may see the text, the keyboard included.</summary>
        public static bool IsSecret(this CoreTextInputScope scope) =>
            scope.GetKeyboard() is KeyboardKind.Password or KeyboardKind.PinDigits;
    }
}
