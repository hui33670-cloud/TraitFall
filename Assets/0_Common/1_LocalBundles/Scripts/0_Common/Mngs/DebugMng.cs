using KGSHLib;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace kgsh.debug.log
{
    public class DebugMng : Singleton<DebugMng>
    {
        /// <summary>
        /// 에러 발생시 서버에 보냅니다.
        /// </summary>
        public void D(string contents,
            [CallerMemberName] string memberName = "",
            [CallerFilePath] string filePath = "",
            [CallerLineNumber] int lineNumber = 0)
        {
            string _location = $"{System.IO.Path.GetFileNameWithoutExtension(filePath)}.{memberName}() Line number:{lineNumber}";
            string _contents = $"[Content] = {contents}  [Location] = {_location}";

            var debugType = (HGameInstance.I != null) ? HGameInstance.I.debugType : E_DEBUG.LOCAL;
            switch (debugType)
            {
                case E_DEBUG.LOCAL:
                    Debug.Log(_contents);
                    break;
                case E_DEBUG.SERVER_LOCAL:
                    Debug.Log(_contents);
                    break;
                case E_DEBUG.SERVER:
                    break;
            }
        }
    }
}
