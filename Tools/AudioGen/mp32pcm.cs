using System;
using System.IO;
using System.Runtime.InteropServices;

public static class Program {
    const int MF_VERSION = 0x00020070;
    const int MFSTARTUP_NOSOCKET = 1;
    const int MF_SOURCE_READER_FIRST_AUDIO_STREAM = unchecked((int)0xFFFFFFFD);
    const int MF_SOURCE_READERF_ENDOFSTREAM = 0x00000002;

    static readonly Guid MFMediaType_Audio = new Guid("73647561-0000-0010-8000-00AA00389B71");
    static readonly Guid MFAudioFormat_PCM = new Guid("00000001-0000-0010-8000-00AA00389B71");
    static readonly Guid MF_MT_MAJOR_TYPE = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
    static readonly Guid MF_MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
    static readonly Guid MF_MT_AUDIO_SAMPLES_PER_SECOND = new Guid("5faeeae7-0290-4c31-9e8a-c534f68d9dba");
    static readonly Guid MF_MT_AUDIO_NUM_CHANNELS = new Guid("37e48bf5-645e-4c5b-89de-ada9e29b696a");
    static readonly Guid MF_MT_AUDIO_BITS_PER_SAMPLE = new Guid("f2deb57f-40fa-4764-aa33-ed4f2d1ff669");

    [DllImport("mfplat.dll", ExactSpelling = true)]
    static extern int MFStartup(int Version, int dwFlags);
    [DllImport("mfplat.dll", ExactSpelling = true)]
    static extern int MFShutdown();
    [DllImport("mfplat.dll", ExactSpelling = true)]
    static extern int MFCreateMediaType(out IMFMediaType ppMFType);
    [DllImport("mfreadwrite.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    static extern int MFCreateSourceReaderFromURL(string pwszURL, IntPtr pAttributes, out IMFSourceReader ppSourceReader);

    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFAttributes {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown();
        [PreserveSig] int SetItem(); [PreserveSig] int DeleteItem(); [PreserveSig] int DeleteAllItems();
        [PreserveSig] int SetUINT32(ref Guid guidKey, uint unValue);
        [PreserveSig] int SetUINT64(); [PreserveSig] int SetDouble();
        [PreserveSig] int SetGUID(ref Guid guidKey, ref Guid guidValue);
    }

    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaType : IMFAttributes {}

    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFMediaBuffer {
        [PreserveSig] int Lock(out IntPtr ppbBuffer, out int pcbMaxLength, out int pcbCurrentLength);
        [PreserveSig] int Unlock();
        [PreserveSig] int GetCurrentLength(out int pcbCurrentLength);
        [PreserveSig] int SetCurrentLength(int cbCurrentLength);
        [PreserveSig] int GetMaxLength(out int pcbMaxLength);
    }

    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSample {
        void GetItem(); void GetItemType(); void CompareItem(); void Compare(); void GetUINT32(); void GetUINT64(); void GetDouble(); void GetGUID(); void GetStringLength(); void GetString(); void GetAllocatedString(); void GetBlobSize(); void GetBlob(); void GetAllocatedBlob(); void GetUnknown(); void SetItem(); void DeleteItem(); void DeleteAllItems(); void SetUINT32(); void SetUINT64(); void SetDouble(); void SetGUID(); void SetString(); void SetBlob(); void SetUnknown(); void LockStore(); void UnlockStore(); void GetCount(); void GetItemByIndex(); void CopyAllItems();
        [PreserveSig] int GetSampleFlags(out int pdwSampleFlags);
        [PreserveSig] int SetSampleFlags(int dwSampleFlags);
        [PreserveSig] int GetSampleTime(out long phnsSampleTime);
        [PreserveSig] int SetSampleTime(long hnsSampleTime);
        [PreserveSig] int GetSampleDuration(out long phnsSampleDuration);
        [PreserveSig] int SetSampleDuration(long hnsSampleDuration);
        [PreserveSig] int GetBufferCount(out int pdwBufferCount);
        [PreserveSig] int GetBufferByIndex(int dwIndex, out IMFMediaBuffer ppBuffer);
        [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer ppBuffer);
    }

    [ComImport, Guid("70ae66f2-c809-4e4f-8915-bdcb406b7993"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMFSourceReader {
        [PreserveSig] int GetStreamSelection(int dwStreamIndex, out bool pfSelected);
        [PreserveSig] int SetStreamSelection(int dwStreamIndex, bool fSelected);
        [PreserveSig] int GetNativeMediaType(int dwStreamIndex, int dwMediaTypeIndex, out IMFMediaType ppMediaType);
        [PreserveSig] int GetCurrentMediaType(int dwStreamIndex, out IMFMediaType ppMediaType);
        [PreserveSig] int SetCurrentMediaType(int dwStreamIndex, IntPtr pdwReserved, IMFMediaType pMediaType);
        [PreserveSig] int SetCurrentPosition(ref Guid guidTimeFormat, IntPtr varPosition);
        [PreserveSig] int ReadSample(int dwStreamIndex, int dwControlFlags, out int pdwActualStreamIndex, out int pdwStreamFlags, out long pllTimestamp, out IMFSample ppSample);
    }

    public static int Main(string[] args) {
        if (args.Length < 2) return 1;
        string inPath = Path.GetFullPath(args[0]);
        string outPcm = Path.GetFullPath(args[1]);
        int hr = MFStartup(MF_VERSION, MFSTARTUP_NOSOCKET);
        if (hr < 0) Marshal.ThrowExceptionForHR(hr);
        IMFSourceReader reader = null;
        try {
            hr = MFCreateSourceReaderFromURL(inPath, IntPtr.Zero, out reader);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            hr = reader.SetStreamSelection(MF_SOURCE_READER_FIRST_AUDIO_STREAM, true);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            IMFMediaType outType;
            hr = MFCreateMediaType(out outType);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);
            Guid gMajor = MF_MT_MAJOR_TYPE, vMajor = MFMediaType_Audio;
            Guid gSub = MF_MT_SUBTYPE, vSub = MFAudioFormat_PCM;
            Guid gRate = MF_MT_AUDIO_SAMPLES_PER_SECOND, gCh = MF_MT_AUDIO_NUM_CHANNELS, gBits = MF_MT_AUDIO_BITS_PER_SAMPLE;
            outType.SetGUID(ref gMajor, ref vMajor);
            outType.SetGUID(ref gSub, ref vSub);
            outType.SetUINT32(ref gRate, 44100);
            outType.SetUINT32(ref gCh, 1);
            outType.SetUINT32(ref gBits, 16);
            hr = reader.SetCurrentMediaType(MF_SOURCE_READER_FIRST_AUDIO_STREAM, IntPtr.Zero, outType);
            Marshal.ReleaseComObject(outType);
            if (hr < 0) Marshal.ThrowExceptionForHR(hr);

            using (var fs = new FileStream(outPcm, FileMode.Create, FileAccess.Write)) {
                while (true) {
                    int actualIdx, flags;
                    long ts;
                    IMFSample sample;
                    hr = reader.ReadSample(MF_SOURCE_READER_FIRST_AUDIO_STREAM, 0, out actualIdx, out flags, out ts, out sample);
                    if (hr < 0) Marshal.ThrowExceptionForHR(hr);
                    if ((flags & MF_SOURCE_READERF_ENDOFSTREAM) != 0) break;
                    if (sample == null) continue;
                    IMFMediaBuffer buf;
                    hr = sample.ConvertToContiguousBuffer(out buf);
                    if (hr >= 0 && buf != null) {
                        IntPtr ptr; int maxLen, curLen;
                        hr = buf.Lock(out ptr, out maxLen, out curLen);
                        if (hr >= 0 && curLen > 0) {
                            byte[] chunk = new byte[curLen];
                            Marshal.Copy(ptr, chunk, 0, curLen);
                            fs.Write(chunk, 0, curLen);
                            buf.Unlock();
                        }
                        Marshal.ReleaseComObject(buf);
                    }
                    Marshal.ReleaseComObject(sample);
                }
            }
            return 0;
        } finally {
            if (reader != null) Marshal.ReleaseComObject(reader);
            MFShutdown();
        }
    }
}
