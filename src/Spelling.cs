using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Collections.Generic;

namespace U8Edit
{
    [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellFactory
    {
        IntPtr Languages();
        [return: MarshalAs(UnmanagedType.Bool)]
        bool Supported([MarshalAs(UnmanagedType.LPWStr)] string language);
        IChecker Create([MarshalAs(UnmanagedType.LPWStr)] string language);
    }

    [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IChecker
    {
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string Language();
        IErrors Check([MarshalAs(UnmanagedType.LPWStr)] string text);
    }

    [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IErrors
    {
        [PreserveSig]
        int Next(out ISpellingError error);
    }

    [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISpellingError
    {
        uint Start();
        uint Length();
    }

    internal sealed class Spelling : IDisposable
    {
        IChecker checker;
        public Spelling()
        {
            var factory = (ISpellFactory)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC"), true));
            try
            {
                string language = CultureInfo.CurrentCulture.Name;
                if (!factory.Supported(language))
                    language = "en-US";
                if (!factory.Supported(language))
                    throw new InvalidOperationException("Install a Windows spelling dictionary for your language or English (US).");
                checker = factory.Create(language);
            }
            finally
            {
                Marshal.ReleaseComObject(factory);
            }
        }

        public List<Tuple<int, int>> Errors(string text)
        {
            var result = new List<Tuple<int, int>>();
            var errors = checker.Check(text);
            try
            {
                ISpellingError error;
                while (errors.Next(out error) == 0 && error != null)
                {
                    try
                    {
                        result.Add(Tuple.Create((int)error.Start(), (int)error.Length()));
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(error);
                    }
                }
            }
            finally
            {
                Marshal.ReleaseComObject(errors);
            }

            return result;
        }

        public void Dispose()
        {
            if (checker != null)
                Marshal.ReleaseComObject(checker);
            checker = null;
        }
    }
}
