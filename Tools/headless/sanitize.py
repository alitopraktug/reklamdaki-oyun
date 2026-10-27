# Ads.cs / Store.cs'ten bu ortamda bulunmayan paketlere (LevelPlay, Unity IAP) bağlı sınıfları çıkarıp yerine boş taklit koyar.
import sys, re
src, dst = sys.argv[1], sys.argv[2]
s = open(src, encoding='utf-8').read()
s = re.sub(r'using (Unity\.Services\.LevelPlay|UnityEngine\.Purchasing);\n', '', s)
def drop(cls, repl):
    global s
    i = s.index('public class ' + cls)
    j = s.index('{', i); d = 0; k = j
    while True:
        if s[k] == '{': d += 1
        elif s[k] == '}':
            d -= 1
            if d == 0: break
        k += 1
    s = s[:i] + repl + s[k+1:]
if 'class LevelPlayAds' in s: drop('LevelPlayAds', 'public class LevelPlayAds : NoAds { public LevelPlayAds(string a, string b) { } }')
if 'class UnityIapStore' in s: drop('UnityIapStore', 'public class UnityIapStore : NoStore { }')
open(dst, 'w', encoding='utf-8').write(s)
