(function () {
  var keywords = (
    "abstract as base bool break byte case catch char checked class const continue " +
    "decimal default delegate do double else enum event explicit extern false finally " +
    "fixed float for foreach goto if implicit in int interface internal is lock long " +
    "namespace new null object operator out override params private protected public " +
    "readonly ref return sbyte sealed short sizeof stackalloc static string struct " +
    "switch this throw true try typeof uint ulong unchecked unsafe ushort using var " +
    "virtual void volatile while get set where"
  ).split(" ");

  var types = (
    "Singleton SingleState MultState StateRoot GameSoundMng SecurityMng CamShake Fps " +
    "TimeCtrl Zip ConnectivityCtrl TCP UDP stHeader AudioSourceInfo LibInfo " +
    "MonoBehaviour GameObject AudioClip AudioSource Debug List Dictionary Action " +
    "String Byte Int32 Version Vector3 Coroutine IEnumerator MyApp MySound MySecurity " +
    "StageMng IdleState PlayState GameTcp GameUdp UserFps"
  ).split(" ");

  var kwSet = {};
  var typeSet = {};
  for (var i = 0; i < keywords.length; i++) kwSet[keywords[i]] = true;
  for (var j = 0; j < types.length; j++) typeSet[types[j]] = true;

  function esc(s) {
    return s.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;");
  }

  function highlight(src) {
    var out = "";
    var i = 0;
    var n = src.length;

    function take(len, cls) {
      out += '<span class="' + cls + '">' + esc(src.substr(i, len)) + "</span>";
      i += len;
    }

    while (i < n) {
      var c = src.charAt(i);
      var two = src.substr(i, 2);

      if (two === "//") {
        var end = src.indexOf("\n", i);
        if (end < 0) end = n;
        take(end - i, "cm");
        continue;
      }
      if (two === "/*") {
        var endb = src.indexOf("*/", i + 2);
        take((endb < 0 ? n : endb + 2) - i, "cm");
        continue;
      }
      if (c === '"') {
        var k = i + 1;
        while (k < n) {
          if (src.charAt(k) === "\\") { k += 2; continue; }
          if (src.charAt(k) === '"') { k++; break; }
          k++;
        }
        take(k - i, "str");
        continue;
      }
      if (c >= "0" && c <= "9") {
        var kn = i + 1;
        while (kn < n && /[0-9.fF]/.test(src.charAt(kn))) kn++;
        take(kn - i, "num");
        continue;
      }
      if (/[A-Za-z_]/.test(c)) {
        var kw = i + 1;
        while (kw < n && /[A-Za-z0-9_]/.test(src.charAt(kw))) kw++;
        var word = src.substring(i, kw);
        var after = src.substring(kw).replace(/^\s+/, "");
        if (kwSet[word]) take(kw - i, "kw");
        else if (typeSet[word]) take(kw - i, "ty");
        else if (after.charAt(0) === "(") take(kw - i, "fn");
        else {
          out += esc(word);
          i = kw;
        }
        continue;
      }
      out += esc(c);
      i++;
    }
    return out;
  }

  function run() {
    var blocks = document.querySelectorAll("pre");
    for (var b = 0; b < blocks.length; b++) {
      var pre = blocks[b];
      if (pre.getAttribute("data-hl") === "1") continue;
      var text = pre.textContent;
      if (!text) continue;
      pre.innerHTML = highlight(text.replace(/\n$/, ""));
      pre.setAttribute("data-hl", "1");
    }
  }

  if (document.readyState === "loading")
    document.addEventListener("DOMContentLoaded", run);
  else
    run();
})();
