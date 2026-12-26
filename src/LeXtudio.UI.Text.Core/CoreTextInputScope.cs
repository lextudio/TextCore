namespace LeXtudio.UI.Text.Core
{
    /// <summary>
    /// What kind of text an editor takes, with the names and values of Windows. A phone chooses its keyboard by it, a Wayland
    /// input method its layout; most values only say more precisely what the text is and get the keyboard for text.
    /// </summary>
    public enum CoreTextInputScope
    {
        /// <summary>Nothing in particular.</summary>
        Default = 0,

        /// <summary>Url.</summary>
        Url = 1,

        /// <summary>File path.</summary>
        FilePath = 2,

        /// <summary>File name.</summary>
        FileName = 3,

        /// <summary>Email user name.</summary>
        EmailUserName = 4,

        /// <summary>Email address.</summary>
        EmailAddress = 5,

        /// <summary>User name.</summary>
        UserName = 6,

        /// <summary>Personal full name.</summary>
        PersonalFullName = 7,

        /// <summary>Personal name prefix.</summary>
        PersonalNamePrefix = 8,

        /// <summary>Personal given name.</summary>
        PersonalGivenName = 9,

        /// <summary>Personal middle name.</summary>
        PersonalMiddleName = 10,

        /// <summary>Personal surname.</summary>
        PersonalSurname = 11,

        /// <summary>Personal name suffix.</summary>
        PersonalNameSuffix = 12,

        /// <summary>Address.</summary>
        Address = 13,

        /// <summary>Address postal code.</summary>
        AddressPostalCode = 14,

        /// <summary>Address street.</summary>
        AddressStreet = 15,

        /// <summary>Address state or province.</summary>
        AddressStateOrProvince = 16,

        /// <summary>Address city.</summary>
        AddressCity = 17,

        /// <summary>Address country name.</summary>
        AddressCountryName = 18,

        /// <summary>Address country short name.</summary>
        AddressCountryShortName = 19,

        /// <summary>Currency amount and symbol.</summary>
        CurrencyAmountAndSymbol = 20,

        /// <summary>Currency amount.</summary>
        CurrencyAmount = 21,

        /// <summary>Date.</summary>
        Date = 22,

        /// <summary>Date month.</summary>
        DateMonth = 23,

        /// <summary>Date day.</summary>
        DateDay = 24,

        /// <summary>Date year.</summary>
        DateYear = 25,

        /// <summary>Date month name.</summary>
        DateMonthName = 26,

        /// <summary>Date day name.</summary>
        DateDayName = 27,

        /// <summary>Digits.</summary>
        Digits = 28,

        /// <summary>Number.</summary>
        Number = 29,

        /// <summary>Single character.</summary>
        SingleCharacter = 30,

        /// <summary>A password: the keyboard neither shows, learns nor corrects it, and never sees the text.</summary>
        Password = 31,

        /// <summary>Telephone number.</summary>
        TelephoneNumber = 32,

        /// <summary>Telephone country code.</summary>
        TelephoneCountryCode = 33,

        /// <summary>Telephone area code.</summary>
        TelephoneAreaCode = 34,

        /// <summary>Telephone local number.</summary>
        TelephoneLocalNumber = 35,

        /// <summary>Time.</summary>
        Time = 36,

        /// <summary>Time hour.</summary>
        TimeHour = 37,

        /// <summary>Time minute or second.</summary>
        TimeMinuteOrSecond = 38,

        /// <summary>Number full width.</summary>
        NumberFullWidth = 39,

        /// <summary>Alphanumeric half width.</summary>
        AlphanumericHalfWidth = 40,

        /// <summary>Alphanumeric full width.</summary>
        AlphanumericFullWidth = 41,

        /// <summary>Currency chinese.</summary>
        CurrencyChinese = 42,

        /// <summary>Bopomofo.</summary>
        Bopomofo = 43,

        /// <summary>Hiragana.</summary>
        Hiragana = 44,

        /// <summary>Katakana half width.</summary>
        KatakanaHalfWidth = 45,

        /// <summary>Katakana full width.</summary>
        KatakanaFullWidth = 46,

        /// <summary>Hanja.</summary>
        Hanja = 47,

        /// <summary>Hangul half width.</summary>
        HangulHalfWidth = 48,

        /// <summary>Hangul full width.</summary>
        HangulFullWidth = 49,

        /// <summary>Search.</summary>
        Search = 50,

        /// <summary>Formula.</summary>
        Formula = 51,

        /// <summary>Search incremental.</summary>
        SearchIncremental = 52,

        /// <summary>Chinese half width.</summary>
        ChineseHalfWidth = 53,

        /// <summary>Chinese full width.</summary>
        ChineseFullWidth = 54,

        /// <summary>Native script.</summary>
        NativeScript = 55,

        /// <summary>Text.</summary>
        Text = 57,

        /// <summary>Chat.</summary>
        Chat = 58,

        /// <summary>Name or phone number.</summary>
        NameOrPhoneNumber = 59,

        /// <summary>Email user name or address.</summary>
        EmailUserNameOrAddress = 60,

        /// <summary>Text the keyboard must not learn.</summary>
        Private = 61,

        /// <summary>Maps.</summary>
        Maps = 62,

        /// <summary>A password of digits, treated like <see cref="Password"/>.</summary>
        PasswordNumeric = 63,

        /// <summary>A PIN of digits, treated like <see cref="Password"/>.</summary>
        PinNumeric = 64,

        /// <summary>A PIN of letters and digits, treated like <see cref="Password"/>.</summary>
        PinAlphanumeric = 65,

        /// <summary>Formula number.</summary>
        FormulaNumber = 67,

        /// <summary>Chat without emoji.</summary>
        ChatWithoutEmoji = 68,
    }
}
