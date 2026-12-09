# Blink

A fast Jinja/Nunjucks-style HTML template engine for .NET 8+. No dependencies. Each template is compiled once and cached; the engine is thread-safe. Escaping is on by default, and errors tell you the file, line, column and usually what to do.

```html
{% extends "base.html" %}
{% block body %}
  <h1>{{ title }}</h1>
  {% for p in posts %}
    <article><a href="/p/{{ p.slug }}">{{ p.title }}</a> <small>{{ p.publishedAt|date("MMM d, yyyy") }}</small></article>
  {% else %}
    <p>No posts yet.</p>
  {% endfor %}
{% endblock %}
```

## Install

```
dotnet add package Blink-Templates
```

Using the Enigma web framework? Add `Enigma-Blink` instead (it brings this package) for `app.UseBlink("views")` and `res.Render("home", model)`.

## Use

```csharp
using Blink;

// Templates from a folder (cached; reloaded when a file changes if AutoReload is on)
var blink = new BlinkEngine("views");
string html = blink.Render("home", new { title = "Hello", posts });

// From a string
string s = blink.RenderString("Hi {{ name }}", new { name = "Ada" });

// Templates from memory or a database: use a loader
var engine = new BlinkEngine(
    new DictionaryLoader(new Dictionary<string, string> { ["page.html"] = "<b>{{ x }}</b>" }),
    new BlinkOptions { AutoEscape = true, StrictUndefined = false });
```

Keep **one engine per set of templates** for the life of the app: it holds the compiled cache. The model can be an anonymous object, a record, a class or a dictionary. Member names match in any letter case (`post.title` finds `Title`).

`BlinkOptions`: `AutoEscape` (default on), `StrictUndefined` (a missing variable is an error, with hints; good in development), `AutoReload`, `TrimBlocks`, `LStripBlocks`, `DefaultExtension` (names without an extension get `.html`).

Variables are looked up in this order, later winning: engine globals, `locals` passed to `Render`, then the model.

## Syntax

```
{{ expression }}          print (escaped)
{% tag %}                 logic
{# comment #}             removed
{%- tag -%}  {{- x -}}    a dash trims whitespace on that side
{% raw %}...{% endraw %}  printed as is
```

**Escaping is on by default.** Use `{{ html|safe }}` only for HTML you trust. `{{ x|tojson }}` is safe inside `<script>`.

**Expressions:** strings, numbers, `true false none`, lists `[1, 2]`, dicts `{'a': 1}`; `a.b`, `a['b']`, `list[-1]`; `+ - * / // % **`; `~` joins text; comparisons; `and or not`; `in`, `not in`; `a if cond else b` (the `else` is required); `x is defined`, `is none`, `is even`, `is divisibleby(3)`; filters `x|upper|truncate(20)` with named arguments.

| Tag | |
|---|---|
| `if / elif / else / endif` | |
| `for x in xs [if cond] / else / endfor` | `loop.index`, `index0`, `first`, `last`, `length`, `revindex`, `loop.cycle('a','b')`; `for k, v in dict` works |
| `set x = expr`, `set x ... endset` | the block form captures output; `namespace(n=0)` for counters |
| `extends`, `block ... endblock`, `super()` | inheritance to any depth. In a child template only what is inside blocks is rendered |
| `include "x.html" [ignore missing]` | sees the current variables |
| `macro name(a, b=1) ... endmacro` | returns safe HTML |
| `import "f.html" as f`, `from "f.html" import a, b as c` | macros and `set` values of another file |

A macro defined in the same file sees the page's variables. A macro you **import** from another file does not: pass what it needs as arguments (`{{ m.field(form, errors, 'title') }}`).

**Filters:** `upper lower capitalize title trim safe escape(e) striptags nl2br urlencode length(count) default(d) first last reverse join list sort unique batch sum min max map selectattr rejectattr items keys values replace truncate wordcount indent int float string abs round tojson date pluralize filesizeformat format`.
**Tests:** `defined undefined none string number integer float boolean true false mapping iterable sequence even odd divisibleby lower upper empty`.
**Globals:** `range()`, `namespace()`, `now()`, `dict()`.
**Methods** (a small safe set): `.upper() .lower() .strip() .split() .replace() .startswith() .endswith() .title() .capitalize()`, `d.get(k, default)`, `d.items() .keys() .values()`.
`date` takes a .NET format string: `{{ d|date("yyyy-MM-dd HH:mm") }}`.

## Extend it

```csharp
blink.AddFilter("money", v => Convert.ToDecimal(v).ToString("C"));            // {{ price|money }}
blink.AddFilter("clip", (v, args) => Rt.ToStr(v)[..Math.Min(5, Rt.ToStr(v).Length)]);
blink.AddFunction("url_for", args => "/" + args.Str(0));                       // {{ url_for("login") }}
blink.AddGlobal("siteName", "My Shop");
blink.AddTest("positive", (v, args) => Convert.ToDouble(v) > 0);              // {% if n is positive %}
```

Return `BlinkEngine.Safe(html)` from a filter or function when its result is HTML that must not be escaped.

## Errors

```
Template error in post.html at line 12, column 13: 'user' is not defined.
  11 |   <h1>{{ post.title }}</h1>
  12 |   <p>By {{ user.name }}</p>
     |            ^
Hint: Did you mean 'users'? Variables available here: post, users.
```

Unknown filters, tests and tags ("did you mean"), unclosed or stray tags, duplicate blocks, missing templates (listing the ones that exist), wrong macro arguments, include/extends loops and errors inside included files are all reported this way. Catch `BlinkException` for `TemplateName`, `Line`, `Column`, `Snippet`, `Hint`, `Summary`. To check a template without rendering it (for example in an editor that must refuse a broken save), call `Compile(source, name)` on the engine, or `GetTemplate(name)` for one that is already loaded.

## Security and limits

- **Templates are code.** Only load templates you wrote or reviewed. Do not render template text supplied by untrusted users. Their *data* is fine: it is escaped. Templates can read public properties, fields and dictionary keys, but cannot call arbitrary methods or use reflection.
- Not supported (yet): `{% call %}`/`caller()`, `{% filter %}`, `{% with %}`, `{% autoescape %}` blocks, slices `x[1:3]`, `loop.previtem`, line statements, and async rendering (rendering is synchronous and in memory; load your data first).
- A filter applied to a `|safe` value returns plain text that is escaped again, so apply `|safe` last: `{{ x|upper|safe }}`.
- `{{ x }}` prints `true`/`false`, nothing for `none`, and dates as `yyyy-MM-dd HH:mm:ss`; use `|date` for anything else.

## License

MIT
