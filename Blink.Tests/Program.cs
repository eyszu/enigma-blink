using Blink;

int passed = 0, failed = 0;
void Check(string name, bool ok, string? detail = null)
{
    if (ok) { passed++; Console.WriteLine($"  ok   {name}"); }
    else { failed++; Console.WriteLine($"  FAIL {name}  {detail}"); }
}

var engine = new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>()));
string R(string tpl, object? model = null, BlinkEngine? e = null)
{
    try { return (e ?? engine).RenderString(tpl, model); }
    catch (Exception ex) { return "EXC: " + ex.Message; }
}

void Eq(string name, string tpl, string expected, object? model = null, BlinkEngine? e = null)
{
    string got = R(tpl, model, e);
    Check(name, got == expected, $"\n       expected: {expected}\n       got:      {got}");
}

BlinkException? Err(string tpl, object? model = null, BlinkEngine? e = null)
{
    try { (e ?? engine).RenderString(tpl, model); return null; }
    catch (BlinkException ex) { return ex; }
}

// ---------------------------------------------------------------- basics
Console.WriteLine("basics");
Eq("plain text", "hello", "hello");
Eq("variable", "Hi {{ name }}!", "Hi Ada!", new { name = "Ada" });
Eq("dictionary model", "{{ a }}-{{ b }}", "1-x", new Dictionary<string, object?> { ["a"] = 1, ["b"] = "x" });
Eq("nested members", "{{ user.address.city }}", "Oslo", new { user = new { address = new { city = "Oslo" } } });
Eq("any letter case on members", "{{ post.title }} {{ post.Views }}", "T 5", new { post = new Post("T", 5, true, []) });
Eq("index list/dict/string", "{{ xs[1] }} {{ xs[-1] }} {{ d['k'] }} {{ s[0] }}", "b c v h", new { xs = new[] { "a", "b", "c" }, d = new Dictionary<string, string> { ["k"] = "v" }, s = "hey" });
Eq("literals", "{{ 1 }} {{ 2.5 }} {{ 'a' }} {{ \"b\" }} {{ true }} {{ none }} {{ [1, 2] }}", "1 2.5 a b true  [1, 2]");
Eq("comments vanish", "a{# note #}b{# {{ x }} #}c", "abc");
Eq("raw block", "{% raw %}{{ not parsed }} {% if %}{% endraw %}!", "{{ not parsed }} {% if %}!");
Eq("string with }} inside", "{{ '}}' }}", "}}");

// ---------------------------------------------------------------- escaping
Console.WriteLine("escaping");
Eq("autoescape on by default", "{{ x }}", "&lt;b&gt; &amp; &quot;q&quot; &#39;s&#39;", new { x = "<b> & \"q\" 's'" });
Eq("|safe skips escaping", "{{ x|safe }}", "<b>", new { x = "<b>" });
Eq("|escape does not double escape", "{{ x|escape }}|{{ x|escape|escape }}", "&lt;|&lt;", new { x = "<" });
Eq("|e alias", "{{ x|e }}", "&lt;", new { x = "<" });
Eq("literals in template are escaped too", "{{ '<i>' }}", "&lt;i&gt;");
Eq("SafeString values pass through", "{{ x }}", "<b>", new { x = BlinkEngine.Safe("<b>") });
Eq("autoescape off option", "{{ x }}", "<b>", new { x = "<b>" }, new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>()), new BlinkOptions { AutoEscape = false }));
Eq("text outside tags is untouched", "<p>a & b</p>", "<p>a & b</p>");
Eq("macro output is not double escaped", "{% macro b(t) %}<b>{{ t }}</b>{% endmacro %}{{ b('<x>') }}", "<b>&lt;x&gt;</b>");
Eq("tojson is safe inside script", "<script>var x = {{ v|tojson }};</script>", "<script>var x = {\"a\":\"\\u003C/script\\u003E\"};</script>", new { v = new { a = "</script>" } });
Eq("nl2br escapes then breaks lines", "{{ x|nl2br }}", "a&lt;b<br>\nc", new { x = "a<b\nc" });

// ---------------------------------------------------------------- expressions
Console.WriteLine("expressions");
Eq("arithmetic", "{{ 1 + 2 * 3 }} {{ (1 + 2) * 3 }} {{ 7 // 2 }} {{ 7 % 3 }} {{ 2 ** 10 }} {{ 7 / 2 }} {{ -3 + 1 }}", "7 9 3 1 1024 3.5 -2");
Eq("string concat with ~", "{{ 'a' ~ 1 ~ 'b' }}", "a1b");
Eq("string + string", "{{ 'a' + 'b' }}", "ab");
Eq("comparison", "{{ 1 < 2 }} {{ 2 <= 2 }} {{ 'a' == 'a' }} {{ 1 != 2 }} {{ 1.0 == 1 }}", "true true true true true");
Eq("and / or / not", "{{ true and false }} {{ false or 'x' }} {{ not false }} {{ 0 or 'zero' }}", "false x true zero");
Eq("in / not in", "{{ 2 in [1, 2] }} {{ 'a' in 'cat' }} {{ 3 not in [1, 2] }} {{ 'k' in d }}", "true true true true", new { d = new Dictionary<string, int> { ["k"] = 1 } });
Eq("ternary", "{{ 'y' if a else 'n' }} {{ 'y' if b else 'n' }} [{{ 'y' if b }}]", "y n []", new { a = true, b = false });
Eq("list and dict literals", "{{ [1, 2, 3]|length }} {{ {'a': 1}.a }}", "3 1");
Eq("is tests", "{{ x is defined }} {{ y is defined }} {{ 4 is even }} {{ 3 is odd }} {{ 9 is divisibleby(3) }} {{ n is none }} {{ 'a' is string }} {{ y is not defined }}", "true false true true true true true true", new { x = 1, n = (string?)null });
Eq("unary minus on variable", "{{ -x }}", "-3", new { x = 3 });
Check("  division by zero message", R("{{ 1 / 0 }}").Contains("Division by zero"));

// ---------------------------------------------------------------- control flow
Console.WriteLine("control flow");
Eq("if / elif / else", "{% if n > 5 %}big{% elif n > 2 %}mid{% else %}small{% endif %}", "mid", new { n = 3 });
Eq("if truthiness of empty list and string", "{% if xs %}a{% else %}b{% endif %}{% if s %}c{% else %}d{% endif %}", "bd", new { xs = Array.Empty<int>(), s = "" });
Eq("for loop", "{% for x in xs %}{{ x }},{% endfor %}", "1,2,3,", new { xs = new[] { 1, 2, 3 } });
Eq("for else on empty", "{% for x in xs %}x{% else %}none{% endfor %}", "none", new { xs = Array.Empty<int>() });
Eq("loop variable", "{% for x in xs %}{{ loop.index }}/{{ loop.length }}{% if loop.first %}F{% endif %}{% if loop.last %}L{% endif %} {% endfor %}", "1/3F 2/3 3/3L ", new { xs = new[] { 'a', 'b', 'c' } });
Eq("loop.cycle", "{% for x in xs %}{{ loop.cycle('odd', 'even') }} {% endfor %}", "odd even odd ", new { xs = new[] { 1, 2, 3 } });
Eq("for over dict with key, value", "{% for k, v in d %}{{ k }}={{ v }};{% endfor %}", "a=1;b=2;", new { d = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 } });
Eq("for with |items", "{% for k, v in d|items %}{{ k }}{{ v }}{% endfor %}", "a1", new { d = new Dictionary<string, int> { ["a"] = 1 } });
Eq("for with inline filter", "{% for x in xs if x > 1 %}{{ x }}{% endfor %}", "23", new { xs = new[] { 1, 2, 3 } });
Eq("for with range", "{% for i in range(3) %}{{ i }}{% endfor %}{% for i in range(1, 7, 2) %}{{ i }}{% endfor %}", "012135");
Eq("nested loops see outer variable", "{% for a in [1,2] %}{% for b in [3,4] %}{{ a }}{{ b }} {% endfor %}{% endfor %}", "13 14 23 24 ");
Eq("loop variable does not leak", "{% for x in [1] %}{% endfor %}[{{ x }}]", "[]");
Eq("for over objects", "{% for p in posts %}{{ p.title }}:{{ p.views }} {% endfor %}", "A:1 B:2 ", new { posts = new[] { new Post("A", 1, true, []), new Post("B", 2, false, []) } });
Eq("set and use", "{% set a = 2 %}{% set b = a * 3 %}{{ b }}", "6");
Eq("set inside loop stays local, namespace accumulates", "{% set ns = namespace(n=0) %}{% for x in [1,2,3] %}{% set ns.n = ns.n + x %}{% endfor %}{{ ns.n }}", "6");
Eq("block set captures output", "{% set greeting %}Hi {{ n }}{% endset %}[{{ greeting }}]", "[Hi Ada]", new { n = "Ada" });

// ---------------------------------------------------------------- filters
Console.WriteLine("filters");
Eq("upper lower title capitalize trim", "{{ ' ab cd '|trim|upper }} {{ 'AB'|lower }} {{ 'hello world'|title }} {{ 'hELLO'|capitalize }}", "AB CD ab Hello World Hello");
Eq("length", "{{ 'abc'|length }} {{ xs|length }} {{ xs|count }}", "3 2 2", new { xs = new[] { 1, 2 } });
Eq("default", "{{ missing|default('x') }} {{ s|default('x') }} {{ e|default('x', true) }} {{ n|default('x') }}", "x s x 0", new { s = "s", e = "", n = 0 });
Eq("join", "{{ xs|join(', ') }} {{ ps|join('/', attribute='title') }}", "1, 2 A/B", new { xs = new[] { 1, 2 }, ps = new[] { new Post("A", 1, true, []), new Post("B", 2, true, []) } });
Eq("first last reverse", "{{ xs|first }}{{ xs|last }}{{ xs|reverse|join }} {{ 'abc'|reverse }}", "13321 cba", new { xs = new[] { 1, 2, 3 } });
Eq("sort with attribute and reverse", "{{ ps|sort(attribute='views')|map(attribute='title')|join }} {{ ps|sort(true, 'views')|map(attribute='title')|join }}", "BAC CAB",
    new { ps = new[] { new Post("A", 2, true, []), new Post("B", 1, true, []), new Post("C", 3, true, []) } });
Eq("unique, batch, sum, min, max", "{{ [1,1,2]|unique|join }} {{ [1,2,3]|batch(2)|length }} {{ [1,2,3]|sum }} {{ [3,1]|min }} {{ [3,1]|max }}", "12 2 6 1 3");
Eq("selectattr / rejectattr / map", "{{ ps|selectattr('published')|map(attribute='title')|join }}{{ ps|rejectattr('published')|map(attribute='title')|join }}", "AB", new { ps = new[] { new Post("A", 1, true, []), new Post("B", 1, false, []) } });
Eq("replace truncate striptags", "{{ 'aXb'|replace('X', '-') }} {{ 'hello wonderful world'|truncate(12) }} {{ '<p>Hi <b>you</b></p>'|striptags }}", "a-b hello... Hi you");
Eq("int float round abs", "{{ '42'|int }} {{ 'x'|int(7) }} {{ '2.5'|float }} {{ 2.567|round(2) }} {{ -3|abs }} {{ 2.5|round }}", "42 7 2.5 2.57 3 3");
Eq("urlencode, pluralize, filesizeformat", "{{ 'a b&c'|urlencode }} item{{ 2|pluralize }} {{ 1|pluralize('y','ies') }} {{ 2048|filesizeformat }}", "a%20b%26c items y 2 KB");
Eq("date filter", "{{ d|date('MMM d, yyyy') }} {{ s|date('yyyy') }}", "Feb 3, 2024 2021", new { d = new DateTime(2024, 2, 3, 0, 0, 0, DateTimeKind.Utc), s = "2021-05-06" });
Eq("format", "{{ '%s is %d'|format('x', 3) }} {{ '{0}-{1}'|format(1, 2) }}", "x is 3 1-2");
Eq("keys values items", "{{ d|keys|join }}{{ d|values|join }}", "ab12", new { d = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 } });
Eq("filter chain and args", "{{ ' Hello '|trim|lower|replace('l', 'L')|truncate(3, true, '!') }}", "he!");
Eq("custom filter", "{{ 'abc'|shout }}", "ABC!", null, new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>())).AddFilter("shout", v => Rt.ToStr(v).ToUpperInvariant() + "!"));
Eq("custom filter with args", "{{ 3|times(4) }}", "12", null, new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>())).AddFilter("times", (v, a) => Convert.ToInt64(v) * a.Int(0)));
Eq("custom global function", "{{ add(2, 3) }} {{ site }}", "5 Blink", null, new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>())).AddFunction("add", a => a.Int(0) + a.Int(1)).AddGlobal("site", "Blink"));
Eq("string methods", "{{ 'abc'.upper() }} {{ 'a,b'.split(',')|length }} {{ 'abc'.startswith('a') }} {{ d.get('z', 'dflt') }}", "ABC 2 true dflt", new { d = new Dictionary<string, string>() });

// ---------------------------------------------------------------- whitespace control
Console.WriteLine("whitespace");
Eq("{%- and -%} trim", "a  \n  {%- if true -%}  \n  b  {%- endif %}\nc", "ab\nc");
Eq("{{- -}} trim", "a   {{- 'b' -}}   c", "abc");
Eq("default keeps newlines after tags", "{% if true %}\nx\n{% endif %}\n", "\nx\n\n");
var trim = new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>()), new BlinkOptions { TrimBlocks = true, LStripBlocks = true });
Eq("trim_blocks + lstrip_blocks", "<ul>\n    {% for x in xs %}\n    <li>{{ x }}</li>\n    {% endfor %}\n</ul>\n", "<ul>\n    <li>1</li>\n    <li>2</li>\n</ul>\n", new { xs = new[] { 1, 2 } }, trim);

// ---------------------------------------------------------------- inheritance, include, macros
Console.WriteLine("inheritance, includes, macros");
var files = new Dictionary<string, string>
{
    ["base.html"] = "<title>{% block title %}Base{% endblock %}</title><main>{% block body %}default body{% endblock %}</main>{% block foot %}F{% endblock %}",
    ["child.html"] = "{% extends 'base.html' %}{% block title %}Child - {{ super() }}{% endblock %}{% block body %}child {{ who }}{% endblock %}",
    ["grand.html"] = "{% extends 'child.html' %}{% block body %}[{{ super() }}]{% endblock %}{% block foot %}G{% endblock %}",
    ["nav.html"] = "nav:{{ who }}:{% for i in [1,2] %}{{ i }}{% endfor %}",
    ["page.html"] = "A{% include 'nav.html' %}B{% include 'missing.html' ignore missing %}C",
    ["forms.html"] = "{% macro input(name, value='', kind='text') %}<input type=\"{{ kind }}\" name=\"{{ name }}\" value=\"{{ value }}\">{% endmacro %}{% macro label(t) %}<label>{{ t }}</label>{% endmacro %}{% set version = 3 %}",
    ["useforms.html"] = "{% import 'forms.html' as f %}{{ f.input('q', kind='search') }}{{ f.label('<Q>') }}{{ f.version }}",
    ["fromforms.html"] = "{% from 'forms.html' import input as inp, label %}{{ inp('a', 'x') }}{{ label('L') }}",
    ["nested.html"] = "{% extends 'base.html' %}{% block body %}{% block inner %}inner{% endblock %}!{% endblock %}",
    ["nested2.html"] = "{% extends 'nested.html' %}{% block inner %}OVERRIDDEN{% endblock %}",
    ["setchild.html"] = "{% extends 'base.html' %}{% set x = 'from child' %}{% block body %}{{ x }}{% endblock %}",
    ["loop_body.html"] = "{% extends 'base.html' %}{% block body %}{% for i in [1,2] %}{{ i }}{% endfor %}{% endblock %}",
    ["selfinc.html"] = "{% include 'selfinc.html' %}",
};
var fe = new BlinkEngine(new DictionaryLoader(files));
string Rf(string name, object? m = null) { try { return fe.Render(name, m); } catch (Exception ex) { return "EXC: " + ex.Message; } }
Check("extends: block override + super()", Rf("child.html", new { who = "Ada" }) == "<title>Child - Base</title><main>child Ada</main>F", Rf("child.html", new { who = "Ada" }));
Check("multi-level extends", Rf("grand.html", new { who = "Z" }) == "<title>Child - Base</title><main>[child Z]</main>G", Rf("grand.html", new { who = "Z" }));
Check("nested blocks and override of inner", Rf("nested2.html") == "<title>Base</title><main>OVERRIDDEN!</main>F", Rf("nested2.html"));
Check("child top-level set is visible in its blocks", Rf("setchild.html") == "<title>Base</title><main>from child</main>F", Rf("setchild.html"));
Check("loops inside blocks", Rf("loop_body.html") == "<title>Base</title><main>12</main>F", Rf("loop_body.html"));
Check("include sees context, ignore missing", Rf("page.html", new { who = "Ada" }) == "Anav:Ada:12BC", Rf("page.html", new { who = "Ada" }));
Check("import as", Rf("useforms.html") == "<input type=\"search\" name=\"q\" value=\"\"><label>&lt;Q&gt;</label>3", Rf("useforms.html"));
Check("from import with alias", Rf("fromforms.html") == "<input type=\"text\" name=\"a\" value=\"x\"><label>L</label>", Rf("fromforms.html"));
Check("endless include is caught, not a stack overflow", Rf("selfinc.html").Contains("too deeply"), Rf("selfinc.html"));
Check("template name without extension", fe.Render("child", new { who = "x" }).Contains("child x"));
Eq("macro defaults and kwargs", "{% macro m(a, b=2, c='z') %}{{ a }}{{ b }}{{ c }}{% endmacro %}{{ m(1) }} {{ m(1, c='q') }} {{ m(1, 5, 'w') }}", "12z 12q 15w");
Eq("macro sees outer context", "{% macro hi() %}hi {{ who }}{% endmacro %}{{ hi() }}", "hi Ada", new { who = "Ada" });
Eq("recursive macro", "{% macro fact(n) %}{% if n <= 1 %}1{% else %}{{ n * (fact(n - 1)|int) }}{% endif %}{% endmacro %}{{ fact(5) }}", "120");

// ---------------------------------------------------------------- strict undefined and errors
Console.WriteLine("undefined and errors");
Eq("lenient: undefined prints nothing", "[{{ nope }}][{{ nope.x.y }}]", "[][]");
Eq("lenient: if on undefined is false", "{% if nope %}a{% else %}b{% endif %}", "b");
var strict = new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>()), new BlinkOptions { StrictUndefined = true });
Eq("strict: if on undefined is still just false", "{% if nope %}a{% else %}b{% endif %}", "b", null, strict);
Eq("strict: default() and is defined still work", "{{ nope|default('d') }} {{ nope is defined }} {{ a.b is defined }}", "d false false", null, strict);
BlinkException? ex1 = Err("<p>{{ post.titel }}</p>", new { post = new Post("T", 1, true, []) }, strict);
Check("strict: typo in member is an error", ex1 != null && ex1.Detail.Contains("post.titel"), ex1?.Message);
Check("strict: hint suggests the right member", ex1 != null && (ex1.Hint ?? "").Contains("Did you mean 'Title'"), ex1?.Hint);
BlinkException? ex2 = Err("a\nb {{ user.name }}\nc", new { users = 1 }, strict);
Check("strict: undefined variable names it and suggests", ex2 != null && ex2.Detail.Contains("'user' is not defined") && (ex2.Hint ?? "").Contains("Did you mean 'users'"), ex2?.Message);
Check("error has line and column", ex2 != null && ex2.Line == 2 && ex2.Column == 6, $"{ex2?.Line}:{ex2?.Column}");
Check("error message shows a snippet with a caret", ex2 != null && ex2.Message.Contains("2 | b {{ user.name }}") && ex2.Message.Contains("^"), ex2?.Message);
Check("error names the template", Err("{{ nope|zzz }}")?.TemplateName == "<string>");

BlinkException? s1 = Err("{% if x %}never closed");
Check("syntax: unclosed if names the tag", s1 != null && s1.Detail.Contains("'{% if %}' tag is never closed") && s1.Line == 1, s1?.Message);
Check("syntax: unknown tag suggests", (Err("{% fro x in y %}{% endfor %}")?.Hint ?? "").Contains("for"), Err("{% fro x in y %}")?.Message);
Check("syntax: stray endif", Err("hi {% endif %}")?.Detail.Contains("no open tag") == true);
Check("syntax: unknown filter suggests", (Err("{{ x|uper }}")?.Hint ?? "").Contains("'upper'"), Err("{{ x|uper }}")?.Message);
Check("syntax: unclosed {{", Err("a {{ b")?.Detail.Contains("Unclosed") == true);
Check("syntax: unclosed string", Err("{{ 'abc }}")?.Detail.Contains("never closed") == true || Err("{{ 'abc }}")?.Detail.Contains("Unclosed") == true);
Check("syntax: empty {{ }}", Err("{{ }}")?.Detail.Contains("Empty") == true);
Check("syntax: unexpected token", Err("{{ 1 + }}")?.Detail.Contains("Unexpected") == true, Err("{{ 1 + }}")?.Message);
Check("syntax: duplicate block", Err("{% block a %}{% endblock %}{% block a %}{% endblock %}")?.Detail.Contains("defined twice") == true);
Check("syntax: mismatched endblock", Err("{% block a %}{% endblock b %}")?.Detail.Contains("does not match") == true);
Check("syntax: error line points at the right line", Err("one\ntwo\n{% foo %}")?.Line == 3);
Check("runtime: macro wrong args", Err("{% macro m(a) %}{% endmacro %}{{ m(1, 2) }}")?.Detail.Contains("takes 1 argument") == true);
Check("runtime: unknown template shows what exists", (Err("{% include 'nav.hmtl' %}", null, fe)?.Hint ?? "").Contains("Did you mean 'nav.html'"), Err("{% include 'nav.hmtl' %}", null, fe)?.Message);
Check("runtime: error inside an included template reports that file", Err("x{% include 'bad.html' %}", null, new BlinkEngine(new DictionaryLoader(new Dictionary<string, string> { ["bad.html"] = "ok\n{{ 1 / 0 }}" })))?.TemplateName == "bad.html");
Check("runtime: filter failure is located", Err("{{ 'x'|date }}") is { IsLocated: true } e && e.Detail.Contains("date"));
Check("runtime: compare incompatible types", Err("{{ 'a' < 1 }}")?.Detail.Contains("Cannot compare") == true);
Check("runtime: calling a non-function", Err("{{ x() }}", new { x = 1 })?.Detail.Contains("not a function") == true);
Check("runtime: unsupported method gives a hint", Err("{{ x.foo() }}", new { x = "s" })?.Hint?.Contains("string methods") == true);

// ---------------------------------------------------------------- caching, reload, safety, threads
Console.WriteLine("engine behaviour");
string dir = Path.Combine(Path.GetTempPath(), "blink-tests-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(dir, "sub"));
File.WriteAllText(Path.Combine(dir, "a.html"), "v1 {{ x }}");
File.WriteAllText(Path.Combine(dir, "sub", "b.html"), "sub {% include 'a.html' %}");
var fsEngine = new BlinkEngine(dir);
Check("file loader renders", fsEngine.Render("a", new { x = 1 }) == "v1 1");
Check("subdirectory templates", fsEngine.Render("sub/b", new { x = 2 }) == "sub v1 2");
Check("compiled template is cached", ReferenceEquals(fsEngine.GetTemplate("a"), fsEngine.GetTemplate("a.html")));
File.WriteAllText(Path.Combine(dir, "a.html"), "v2 {{ x }}");
File.SetLastWriteTimeUtc(Path.Combine(dir, "a.html"), DateTime.UtcNow.AddMinutes(1));
Check("without AutoReload the old version stays", fsEngine.Render("a", new { x = 1 }) == "v1 1");
var reload = new BlinkEngine(dir, new BlinkOptions { AutoReload = true });
Check("AutoReload sees the new file", reload.Render("a", new { x = 1 }) == "v2 1");
File.WriteAllText(Path.Combine(dir, "a.html"), "v3 {{ x }}");
File.SetLastWriteTimeUtc(Path.Combine(dir, "a.html"), DateTime.UtcNow.AddMinutes(2));
Check("AutoReload sees later changes", reload.Render("a", new { x = 1 }) == "v3 1");
Check("path traversal is refused", Err("{% include '../../../etc/passwd' %}", null, fsEngine) != null);
Check("path traversal with absolute-ish name", Err("{% include '/etc/passwd' %}", null, fsEngine) != null);
Check("missing template error lists what exists", (Err("{% include 'zzz' %}", null, fsEngine)?.Hint ?? "").Contains("a.html"));

var shared = new BlinkEngine(new DictionaryLoader(new Dictionary<string, string> { ["t.html"] = "{% for i in range(50) %}{{ n }}-{{ i }},{% endfor %}" }));
var results = new string[64];
Parallel.For(0, 64, i => results[i] = shared.Render("t", new { n = i }));
Check("parallel renders do not interfere", Enumerable.Range(0, 64).All(i => results[i].StartsWith($"{i}-0,") && results[i].EndsWith($"{i}-49,")));

Check("templates cannot reach reflection (Type)", R("{{ x.GetType() }}", new { x = "s" }).StartsWith("EXC"));
Check("templates cannot read Type-valued members", R("{{ x.type }}", new { x = new { type = typeof(string) } }) == "");
Check("anonymous types and records work", R("{{ a.name }}{{ p.title }}", new { a = new Author("N", []), p = new Post("T", 1, true, []) }) == "NT");
Check("JsonElement models work", R("{{ j.a }} {{ j.b.c }} {% for x in j.l %}{{ x }}{% endfor %}", new { j = System.Text.Json.JsonDocument.Parse("{\"a\":1,\"b\":{\"c\":\"x\"},\"l\":[1,2]}").RootElement }) == "1 x 12");
Check("locals are visible and model wins", new BlinkEngine(new DictionaryLoader(new Dictionary<string, string> { ["t.html"] = "{{ a }}{{ b }}" })).Render("t", new { a = "model" }, new Dictionary<string, object?> { ["a"] = "local", ["b"] = "L" }) == "modelL");
Check("set does not leak into locals", Leak());

bool Leak()
{
    var locals = new Dictionary<string, object?> { ["v"] = 1 };
    new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>())).RenderString("{% set v = 2 %}{{ v }}", null, locals);
    return (int)locals["v"]! == 1;
}


// ---------------------------------------------------------------- Enigma integration
Console.WriteLine("Enigma integration");
string views = Path.Combine(Path.GetTempPath(), "blink-views-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(views);
File.WriteAllText(Path.Combine(views, "layout.html"), "<!doctype html><title>{% block title %}Site{% endblock %}</title><nav>{% if user %}hi {{ user.name }}{% else %}guest{% endif %} {{ request.path }}</nav>{% block body %}{% endblock %}");
File.WriteAllText(Path.Combine(views, "home.html"), "{% extends 'layout' %}{% block title %}{{ title }}{% endblock %}{% block body %}<h1>{{ title }}</h1>{% for p in posts %}<p>{{ p }}</p>{% endfor %}{% endblock %}");
File.WriteAllText(Path.Combine(views, "typo.html"), "line one\n<p>{{ titel }}</p>\nline three");
File.WriteAllText(Path.Combine(views, "boom.html"), "secret template text {{ 1 / 0 }}");
File.WriteAllText(Path.Combine(views, "404.html"), "nothing at {{ request.path }}");

var web = new Enigma.EnigmaApp(new Enigma.EnigmaOptions { Reactors = 2, Log = false, Development = true });
web.UseBlink(views, e => e.AddGlobal("site", "Blink Demo"));
web.Use((req, res, next) => { if (req.Query("as") == "ada") req.Set("user", new { name = "Ada" }); return next(); });
web.Get("/", (req, res) => res.Render("home", new { title = "Hello <World>", posts = new[] { "a", "b" } }));
web.Get("/typo", (req, res) => res.Render("typo", new { title = "x" }));
web.Get("/missing", (req, res) => res.Render("nope", null));
web.Get("/gone", (req, res) => res.Status(404).Render("404"));
int webPort = web.Start(0);
using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{webPort}") };
var home = await http.GetAsync("/");
string homeBody = await home.Content.ReadAsStringAsync();
Check("res.Render sends text/html", home.StatusCode == System.Net.HttpStatusCode.OK && home.Content.Headers.ContentType?.MediaType == "text/html", home.Content.Headers.ContentType?.ToString());
Check("layout + block + loop render and escape", homeBody.Contains("<title>Hello &lt;World&gt;</title>") && homeBody.Contains("<h1>Hello &lt;World&gt;</h1><p>a</p><p>b</p>"), homeBody);
Check("request is available to templates", homeBody.Contains("guest /"), homeBody);
Check("req.Set values are visible in templates", (await http.GetStringAsync("/?as=ada")).Contains("hi Ada"));
var gone = await http.GetAsync("/gone");
Check("res.Status(404).Render keeps the status", gone.StatusCode == System.Net.HttpStatusCode.NotFound && (await gone.Content.ReadAsStringAsync()) == "nothing at /gone");
var typo = await http.GetAsync("/typo");
string typoBody = await typo.Content.ReadAsStringAsync();
Check("template error is a 500 whose page shows file, line, snippet and hint in development", typo.StatusCode == System.Net.HttpStatusCode.InternalServerError && typoBody.Contains("typo.html") && typoBody.Contains("line 2") && typoBody.Contains("titel") && typoBody.Contains("Did you mean 'title'"), typoBody.Length > 800 ? typoBody[..800] : typoBody);
var missing = await http.GetAsync("/missing");
string missingBody = await missing.Content.ReadAsStringAsync();
Check("missing view says which templates exist", missing.StatusCode == System.Net.HttpStatusCode.InternalServerError && missingBody.Contains("nope.html") && missingBody.Contains("home.html"), missingBody.Length > 500 ? missingBody[..500] : missingBody);
File.WriteAllText(Path.Combine(views, "home.html"), "{% extends 'layout' %}{% block body %}EDITED{% endblock %}");
File.SetLastWriteTimeUtc(Path.Combine(views, "home.html"), DateTime.UtcNow.AddMinutes(5));
Check("development reloads edited templates without a restart", (await http.GetStringAsync("/")).Contains("EDITED"));
web.Stop();

Environment.SetEnvironmentVariable("ENIGMA_ENV", "production");
var prod = new Enigma.EnigmaApp(new Enigma.EnigmaOptions { Reactors = 1, Log = false });
prod.UseBlink(views);
prod.Get("/typo", (req, res) => res.Render("typo", new { title = "x" }));
prod.Get("/boom", (req, res) => res.Render("boom"));
prod.Get("/", (req, res) => res.Render("typo", new { titel = "ok" }));
int prodPort = prod.Start(0);
using var phttp = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{prodPort}") };
Check("production: lenient mode renders missing variables as empty", (await phttp.GetStringAsync("/typo")).Contains("<p></p>"));
var boom = await phttp.GetAsync("/boom");
string boomBody = await boom.Content.ReadAsStringAsync();
Check("production: a template error is a plain 500 that leaks no template source", boom.StatusCode == System.Net.HttpStatusCode.InternalServerError && !boomBody.Contains("boom.html") && !boomBody.Contains("Division") && !boomBody.Contains("1 / 0"), boomBody);
prod.Stop();
Environment.SetEnvironmentVariable("ENIGMA_ENV", null);
Directory.Delete(views, true);

// ---------------------------------------------------------------- speed (informational)
Console.WriteLine("speed (informational)");
var bench = new BlinkEngine(new DictionaryLoader(new Dictionary<string, string>
{
    ["layout.html"] = "<html><head><title>{% block title %}{% endblock %}</title></head><body>{% block body %}{% endblock %}</body></html>",
    ["list.html"] = "{% extends 'layout.html' %}{% block title %}{{ title }}{% endblock %}{% block body %}<ul>{% for p in posts %}<li class=\"{{ 'odd' if loop.index is odd else 'even' }}\"><a href=\"/p/{{ p.slug }}\">{{ p.title }}</a> by {{ p.author|upper }} ({{ p.views }})</li>{% endfor %}</ul>{% endblock %}",
}));
var model = new { title = "Posts & more", posts = Enumerable.Range(0, 50).Select(i => new { slug = "post-" + i, title = $"Post <{i}>", author = "ada", views = i * 7 }).ToArray() };
for (int i = 0; i < 2000; i++) { bench.Render("list", model); }
var sw = System.Diagnostics.Stopwatch.StartNew();
int n = 20000;
long bytes = 0;
for (int i = 0; i < n; i++) { bytes += bench.Render("list", model).Length; }
sw.Stop();
Console.WriteLine($"  info {n / sw.Elapsed.TotalSeconds:N0} renders/sec of a 50-row list page (extends + loop + filters, {bytes / n:N0} chars each, 1 thread)");

Directory.Delete(dir, true);
Console.WriteLine($"\n{passed} passed, {failed} failed");
return failed == 0 ? 0 : 1;

record Post(string Title, int Views, bool Published, string[] Tags);
record Author(string Name, Post[] Posts);
