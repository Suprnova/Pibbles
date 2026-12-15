# Diagnostics

The catalog of every diagnostic code. Each code has one entry here and one in `DiagnosticCatalog`, which the code registers it in. The message and help in a code's row are what the CLI and the language server show ([how diagnostics read](syntax.md#how-diagnostics-read)). As a code is implemented, it also gains a section under [Explanations](#explanations): what it means, an example that triggers it, and how to fix it. `pibbles explain <code>` prints that section, and language-server hovers show it.

## Ranges

| Range | What's in it | Category |
| --- | --- | --- |
| `PIB1xxx` | Files, lines and names ([language reference](language/reference.md), from files and structure to prefixes) | none |
| `PIB2xxx` | Statements ([language reference](language/reference.md#statements)) | none |
| `PIB3xxx` | Expressions and inline text ([language reference](language/reference.md#expressions)) | none |
| `PIB4xxx` | Localization ([localization design](localization.md)) | `localization` |
| `PIB5xxx` | Style ([style rules](semantics.md#style-rules)) | `style` |
| `PIB6xxx` | Spelling ([spell checking](tooling.md#spell-checking)) | `spelling` |

A code's first digit gives its category, a group of codes that writers switch on or off together. The category decides which `pibbles_diagnostic.category-<name>.severity` setting in `.editorconfig` reaches the code, once the category has a code of its own ([configuration](tooling.md#configuration)). It decides whether a `// pibbles-ignore` comment can silence the code: style and spelling only. It also decides whether a line with an error drops the code: style only. A code starting with 1 to 3 has no category. It's one of the story's own checks, and settings reach it only by its own code. A code that changes category gets a new number.

The rest of the number follows the doc that explains the code. A code with no category sits with the construct its rule is about, in the language reference's order, whether the rule is about declaring the construct or using it, and whichever stage finds the problem: every tag code is a PIB12xx, from a tag in the wrong place to an unknown one. Each construct has a hundred. Style codes have a hundred for each group of [style rules](semantics.md#style-rules), localization codes one for translations and one for voice, and spelling codes one. The [codes](#codes) are listed by hundred, and a hundred's codes are numbered from 01.

A new code takes the next free number in its construct's hundred. A new construct takes the next free hundred in its range, and a new category a free first digit, 7 to 9. The codes the [extensions](#with-extensions) reserve stay free. Style and spelling codes keep their numbers from the syntax freeze, and every other code from 1.0. A retired code is never reused ([compatibility](language/reference.md#compatibility)).

`DiagnosticCatalog` keeps each range's descriptors in a file of their own, in code order, such as `DiagnosticCatalog.Style.cs` for PIB5xxx. `DiagnosticCatalog.cs` holds the helpers and `All`, which lists every descriptor in code order. A new range adds its file.

Severities are error, warning, info and hint. `.editorconfig` can change any of them but an error, since a story with an error can't compile ([configuration](tooling.md#configuration)).

"Did you mean" suggestions use edit distance against the relevant symbol kind. They're cheap to add and help a lot with the typos a branching script is most exposed to. A suggestion is the closest name, ignoring case, within `max(1, length / 3)` edits, where an edit inserts, deletes or replaces a letter, or swaps two letters side by side (`thougth` is one edit from `thought`). It also has to share a letter with the name written, so a one-letter name is only ever matched to the same letter in another case. Full-width letters, digits and `＿` count as their ASCII forms, so a tag's value typed `ｈａｐｐｙ` suggests `happy`. Ties go to the name declared first. When nothing is close enough, the help is left out. A name longer than 256 letters gets no suggestion, and isn't offered as one.

## Writing messages

Most people who read a diagnostic are writers, not programmers. Each catalog entry has a **message** and an optional **help** ([how diagnostics read](syntax.md#how-diagnostics-read)).

- **The message says what's wrong, in one plain sentence.** Pibbles speaks as "I", and the reader is "you": *I can't find the end of this `[clue]`.*
- **No compiler words.** Never "token", "parse", "syntax", "statement", "production", "INDENT" or "invalid". "Unexpected" only says something when the message also says what was expected.
- **Quote the reader's own text,** with their names in it, rather than describing it.
- **The message is about the marked text and says all of it,** since CI annotations and the editor show only the message and help.
- **The help is a fix, not a rule.** Where a fix exists, write out the corrected text. "Did you mean" suggestions go here.
- **One problem, one diagnostic.** A message never depends on another one to make sense.

## Codes

Each hundred holds one construct's codes ([ranges](#ranges)).

The style rules, the `style` category (PIB5xxx), are described in full, with why each one exists and its quick fix, in the [semantics design](semantics.md#style-rules). A line with an error gets no style hints. A style hint is silenced for one line by a `// pibbles-ignore PIB5003` comment at the end of that line or on its own line above it, or for a whole file by one on its own line above the file's first node.

### PIB10xx: Files and line structure

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1001 | Error | This line indents with tabs, but the file indents with spaces, so I can't tell which block it belongs to. | Use only spaces or only tabs in a file. Most editors can convert the whole file for you. |
| PIB1002 | Error | I can't tell which block this line belongs to: its indentation doesn't line up with any block above it. | Indent it to match the block it belongs to. |
| PIB1003 | Error | This line is indented, but the line above it doesn't open a block. | Only a block opener such as `@if`, an option (`->`) or an alternative (`- `) can have indented lines under it. |
| PIB1004 | Error | I expected indented lines under `@if $door_open`. | Put the lines it controls below it, indented. |
| PIB1005 | Error | `///` notes aren't supported yet. | For a comment, use `//`. |
| PIB1006 | Error | This line starts with U+3000 (an ideographic space), which doesn't indent. | Indent with spaces or tabs. A space at the start of a line doesn't show in the game, since Pibbles trims it, so delete it if you only meant to space the text. |
| PIB1007 | Error | This file starts with a byte-order mark (U+FEFF), which isn't part of the text. | Delete this first character, or save the file as UTF-8 without a byte-order mark. A program that reads story files should decode them as UTF-8, which removes it. |
| PIB1008 | Error | `@var` can't go inside a node. | Move it above the first `==` line, or below the node's last line. To change a variable here, use `@set`. |
| PIB1009 | Error | This line isn't inside a node. | Add a node header above it: `== name`. |
| PIB1010 | Error | I can't read anything nested more than 64 levels deep. | Move part of it elsewhere: a block into a node of its own, or part of an expression into a variable set on an earlier line. |

### PIB11xx: Tokens and escapes

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1101 | Error | I don't know the escape `\n`. | A backslash only goes before punctuation. To show a backslash, write `\\`. |
| PIB1102 | Warning | I show `【b】` as text, but it looks like `[b]` typed through an input method. | Write `[b]`, typing markers in your input method's direct (half-width) mode. If `【b】` is text, put a backslash before the `【`. |
| PIB1103 | Error | I didn't expect `extra` here. | — |
| PIB1104 | Error | This quoted text never ends. | Add the closing `"` on the same line. |
| PIB1105 | Error | `1e5` isn't a number I can read. | Write numbers with digits and at most one `.`, like `3`, `0.5` or `.5`. A duration ends in `s` or `ms`, like `0.5s`. |
| PIB1106 | Error | I read `＝` (U+FF1D) as `=`, but markers are typed half-width. | Write `@set $met = true`, typing markers in your input method's direct (half-width) mode. |
| PIB1107 | Error | I expected a node name after `@jump`. | — |
| PIB1108 | Error | `99999999999999999999999999999` is too large of a number for me. | Numbers go up to 79228162514264337593543950335. Write a smaller one. |

### PIB12xx: Tags

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1201 | Error | I read `#winning` as a tag, but tags go at the end of the line. | If `#winning` is part of what Mira says, put a backslash before the `#`: `mira: I'm \#winning today.` |
| PIB1202 | Error | `#show-disabled` isn't a tag name: tag names only have letters, digits and `_`. | Write `#show_disabled`. |
| PIB1203 | Error | `#thought` can't go on a node header. | A node header only takes `#was:` tags. Put other tags on the lines inside the node. |
| PIB1204 | Error | `#cam:pan_left #anim:shake` has no line to go with. | Tags go at the end of the line they're for. Move them onto it. |
| PIB1205 | Error | I don't know a tag called `#thougth`. | Did you mean `#thought`? If this is text, escape it: `\#thougth`. |
| PIB1206 | Error | `#thought` doesn't take a value. / `#box` needs a value. | Write `#thought` on its own. / Write a value after the colon: `#box:phone`. |
| PIB1207 | Error | `fone` isn't a value of `box_style`, which `#box` takes. | Use one of `phone` or `letter`. |
| PIB1208 | Error | A tag's value is text, so it can't be `number`. | Use `string`, or an enum to allow only certain values. |

### PIB13xx: Line IDs

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1301 | Error | `#id:K7` isn't a line ID I can use. | Line IDs are lowercase letters, digits and `_`, starting with a letter. `pibbles ids` replaces it with a new one. |
| PIB1302 | Warning | This line has no `#id`. | Run `pibbles ids` to add one. |
| PIB1303 | Error | The line ID `k7qp2x` is also used in story/cellar.pib on line 40. | Delete one of the two IDs and run `pibbles ids` to give that line a new one. |
| PIB1304 | Error | The line ID `intro` is also the name of a node. | Delete the ID and run `pibbles ids` to give the line a new one. |

### PIB14xx: Names and declarations

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1401 | Error | I can't use `kitchen.door` as a name here, because only node names can have dots. | Use a new name, with `_` between words if it needs them. |
| PIB1402 | Error | There's already an enum called `room`, in story/cast.pib on line 8. | Give one of them another name, or remove one. |
| PIB1403 | Error | `happy` is already one of Mira's `pose` values. | Remove the second `happy`, or give it another name. |
| PIB1404 | Error | `if` can't name a command, because I use that word after `@`. | Choose another name. |
| PIB1406 | Error | I don't know a type called `postion`. | Did you mean `position`? |
| PIB1407 | Error | `café` has an accent typed as a separate mark after its letter, but a name has to use the accented letter itself. | Write `café`. If your keyboard types accents as separate marks, as some Vietnamese keyboards do, switch it to precomposed Unicode, then retype the name. |

### PIB15xx: Nodes

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1501 | Error | I can't find a node called `kitchen.dor`. | Did you mean `kitchen.door`? |
| PIB1502 | Error | There's already a node called `kitchen.door`, on line 12. | A node's name, and each old name in its `#was:`, can only be used once in a story. Rename one of them. |
| PIB1503 | Warning | `kitchen.front_door` is an old name of `kitchen.door`. | Use the current name: `kitchen.door`. |

### PIB16xx: Prefixes

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB1601 | Error | `@prefix` has to come first in the file. | Move it to the top. Only comments can go above it. |
| PIB1602 | Error | This file already has a `@prefix`, on line 3. | A file has one prefix at most. To put nodes under two prefixes, split the file in two. |
| PIB1603 | Error | `.leave` is relative, but this file has no `@prefix`. | Write the full name, or add a `@prefix` at the top of the file. |

### PIB20xx: Text lines and speakers

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2001 | Error | This block already has a `name:`. | An actor has one display name. Keep one of the two lines. |
| PIB2002 | Error | This text has U+FFFC in it, which I use internally to mark where an icon goes. | Remove it. To show an icon, write `{icon name}`. |
| PIB2003 | Error | `mira:` has nothing after it. | Write what Mira says after the colon, or write `mira: {w}` for a box with only their name. To set their values without a line, write `mira (value):`. |
| PIB2004 | Error | I don't know an actor called `Note`. | If this line is narration, escape the colon: `Note\:`. |
| PIB2005 | Error | Mira has no value called `smirk`. | Did you mean `smug`? |
| PIB2006 | Error | `(to Rex)` isn't a list of values: each value is a single name. | For how a line is said, use a `//` comment. If this is narration, escape the colon: `mira (to Rex)\:`. |
| PIB2007 | Warning | There's no space after `mira:`. | Add one, or escape the colon if this is narration: `mira\:Hi`. |
| PIB2008 | Error | `shake` has no place after `(mad)`, before the colon. | A speaker takes its values in one parenthesis and nothing else before the colon. For how a line is said, use a `//` comment. If this is narration, escape the colon: `mira (mad) shake\:`. |
| PIB2009 | Error | `happy` and `sad` are both values of Mira's `pose`, and a line sets one value of a channel. | Keep the one you mean. |
| PIB2010 | Error | `none` is already a value of `pose`, so `effect` can't have it too. | A line names a value without its channel, so each value belongs to one channel. Give one of them another name. |
| PIB2011 | Error | I don't know a channel called `pos`. | Did you mean `pose`? |
| PIB2012 | Error | There's already an `@narration`, on line 6. | Narration has one block. Merge the two, or remove one. |
| PIB2014 | Warning | `happy` has no place between `mira` and the colon. | If `happy` is one of `mira`'s values, put it in parentheses: `mira (happy):`. For how a line is said, use a `//` comment. If this is narration, escape the colon: `mira happy\:`. |

### PIB21xx: Choices

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2101 | Error | An option's text can't contain `{w}`. | Pauses, speed changes and commands go in the indented lines under the option. |
| PIB2102 | Info | This option has no text. | Write what the player picks after the `->`. |

### PIB22xx: Conditionals

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2201 | Error | This `@else` has no `@if` to belong to. | Put it right after the `@if` block, at the same indentation as the `@if`. |
| PIB2202 | Error | I didn't expect a `:` on this `@if` line. | Remove it: `@if $door_open`. |
| PIB2203 | Error | `$attempts` is a `number`, but a condition has to be true or false. | Did you mean `$attempts > 0`? |

### PIB23xx: Variables

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2301 | Error | Variables start with `$`, so I need one before `door_open`. | Write `@var $door_open = false`. |
| PIB2302 | Error | I don't know a variable called `$has_kye`. | Did you mean `$has_key`? |
| PIB2303 | Error | `$has_key` holds a `bool`, but this is a `number`. | Use `true` or `false`. |
| PIB2304 | Error | `$where` starts as `left`, so I need its type written out. | Write the type after the variable: `@var $where: position = left`. |

### PIB24xx: Flow

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2401 | Warning | This line never runs, because of the `@jump` above it. | Remove it, or move it above the `@jump`. |
| PIB2402 | Warning | This condition is never true, so the lines under it never run. | Remove them, or write a condition that can change. |
| PIB2403 | Warning | This condition is always true, so the branches after it never run. | Remove the branches after it, or write a condition that can change. |

### PIB25xx: Variations

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2501 | Error | A `@cycle` block can only hold alternatives. | Start each alternative with `- `. |
| PIB2502 | Error | `@if` can't start an alternative. | Put `-` on its own line, and the `@if` on the line below it, indented. |

### PIB26xx: Commands and functions

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB2601 | Error | This argument has no name, but it comes after one that does. | Put unnamed arguments first, then named ones, then `wait` or `nowait`. |
| PIB2602 | Error | There's a space between `has_item` and its `(`. | To call `has_item`, remove the space: `has_item(…)`. |
| PIB2603 | Error | A negative argument has to go in brackets. | Write `(-1)`. |
| PIB2604 | Error | I don't know a command called `@shak`. | Did you mean `@shake_screen`? |
| PIB2605 | Error | `@show` expects a `position` for `at`, but this is a `number`. | Use one of `left`, `center`, `right` or `offscreen`. |
| PIB2606 | Error | `@give_item` can't be used inside a line, because it isn't declared `inline`. | Put it on its own `@` line. |
| PIB2607 | Error | `has_item()` takes only 1 argument. | Remove the extra arguments. |
| PIB2608 | Error | `@show` has no parameter called `att`. | Did you mean `at`? |
| PIB2609 | Error | `near()` needs a value for `where`. | Add it in the brackets, in order. |
| PIB2610 | Error | `@show` already has a value for `who`. | Remove one of them. |
| PIB2611 | Error | I don't know a function called `has_iten`. | Did you mean `has_item`? |
| PIB2612 | Error | `duration` has no default, but it comes after a parameter that has one. | Put the parameters that have defaults last. |

### PIB30xx: Expressions

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB3001 | Error | I can't find the `)` that closes this `(`. | Add the `)` on the same line. |
| PIB3002 | Error | I can't compare three things at once: `$a < $b < $c`. | Compare two at a time: `$a < $b and $b < $c`. |
| PIB3003 | Error | I can't use `<` with a `string` and a `string`. | `<`, `<=`, `>` and `>=` compare two numbers or two durations. |
| PIB3004 | Error | I don't know what `has_key` means here. | Did you mean `$has_key`? |
| PIB3005 | Error | `lfet` isn't a value of `position`. | Did you mean `left`? |
| PIB3006 | Error | I can't compare two names: `left == right`. | Compare a variable with a name instead, like `$where == left`. |
| PIB3007 | Warning | `$total / 0` divides by zero, so it gives 0. | Divide by something that isn't zero. |
| PIB3009 | Warning | `99999999999999999999999999 * 99999999999999999999999999` is more than I can hold, so it gives the closest number I can. | Use smaller numbers. |

### PIB31xx: Markup

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB3101 | Error | I can't find the end of this `[clue]`. | Close it on the same line with `[/clue]`. |
| PIB3102 | Error | I expected `[/i]` here, because `[i]` was opened last. | Close markup in the reverse order you opened it: `[b][i]…[/i][/b]`. |
| PIB3103 | Error | `[/b]` closes markup that was never opened. | If you meant the text `[/b]`, put a backslash before it: `\[/b]`. |
| PIB3104 | Error | I don't know markup called `clu`. | Did you mean `clue`? |

### PIB32xx: Points and values

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB3201 | Error | I don't know what `{name}` means. | To show a variable, write `{$name}`. To call a function, write `{name()}`. If the braces are part of the text, put a backslash before the `{`. |
| PIB3202 | Error | `{w}` takes no value, so I can't use `0.5` after it. | To pause for that long, write `{pause 0.5}`. |
| PIB3203 | Error | I don't know an icon called `interct`. | Did you mean `interact`? |
| PIB3204 | Error | I can't show `$has_key` in text, because it's a `bool`. | Show text that depends on it instead: `{if $has_key}…{else}…{/if}`. |
| PIB3205 | Error | A pause has to be more than zero, but `0` isn't. | Write a pause longer than zero, like `{pause 0.5}`. |

### PIB33xx: Conditional text

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB3301 | Error | I can't find the `{/if}` that ends this `{if}`. | Close it on the same line. |

### PIB50xx: Structure and reuse

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB5001 | Hint | This line is 4 blocks deep, and more than 3 gets hard to follow. | Move the inner blocks into a node of their own and `@call` it, or combine conditions with `and`. |
| PIB5002 | Hint | This option's body is 16 lines long, more than 15, so the rest of the choice ends up far from it. | Move the body into a node of its own and `@jump` to it. |
| PIB5003 | Hint | Mira says this same line in 3 places. | Put it in a node of its own and `@call` that node from each place. If this line should be translated or voiced differently, place `// pibbles-ignore PIB5003` above this line. |
| PIB5004 | Hint | The color `#ff8800` is used in 2 places. | If it means something, such as a clue, give it a name: declare a markup such as `@markup clue`, ask whoever programs the game to style it, and use `[clue]` in each place. |

### PIB51xx: Redundancy

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB5101 | Hint | `sad` does nothing, because Mira's `pose` changes again before a line shows. | Remove `sad`. |
| PIB5102 | Hint | `happy` does nothing, because Mira already has it. | Leave `happy` out of this line. |
| PIB5103 | Hint | This wait does nothing, because the end of the line already waits for a click. | Remove it. |
| PIB5104 | Hint | This wait does nothing, because the `{page}` after it already waits. | Remove it. |
| PIB5105 | Hint | This pause comes right after another one, so the two could be one. | Write one pause: `{pause 0.5}`. |
| PIB5106 | Hint | This `[b]` is empty. | Remove it. |
| PIB5107 | Hint | This `[b]` is inside another one just like it, so it changes nothing. | Remove the inner `[b]` and its `[/b]`. |
| PIB5108 | Hint | This `[b]` starts right where one just like it ends, so the two could be one. | Join them into one span. |
| PIB5109 | Hint | Every branch of this `@if` is the same, so the condition makes no difference. | Keep one copy of the branch, without the condition. |
| PIB5110 | Hint | This `@return` does nothing, since the end of a node returns anyway. | Remove it. |
| PIB5111 | Info | `@prefix .kitchen` doesn't need its dot. | Remove it: `@prefix kitchen`. |

### PIB52xx: Expressions

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB5201 | Hint | Comparing with `true` isn't needed. | Write `$has_key`. |
| PIB5202 | Hint | This can be shorter with `+=`. | Write `@set $attempts += 1`. |

### PIB53xx: Readability

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB5301 | Hint | This line is 321 characters long, more than 300. | Split it into two lines, or into pages with `{page}`. |
| PIB5302 | Hint | This option is 120 characters long, more than 80. | Shorten it to what the player picks. The lines after it can say the rest. |
| PIB5303 | Hint | `HasKey` isn't written in snake_case. | Write it as `has_key`, before anything outside the story uses the name. |
| PIB5304 | Hint | This block is indented 2 spaces, but the file's first block is indented 4 spaces. | Indent it 4 spaces. |
| PIB5305 | Hint | This speaker is spaced differently from the usual `mira (happy, shake):`. | Write `mira (happy, shake):`. |

### PIB54xx: Maintenance

| Code | Default | Message | Help |
| --- | --- | --- | --- |
| PIB5401 | Info | Nothing in the story uses `$old_flag`. | Remove its `@var`, or use it. |

## Explanations

One section per implemented code, headed `### PIB1001`. The CLI embeds this file at build time, so `pibbles explain` and the docs never drift apart.

### PIB1001

**Indentation decides which lines belong to an `@if`, an option or a variation, so a file has to indent the same way throughout.** A tab and a space look different widths in different editors, so Pibbles doesn't guess how many spaces a tab is worth. The first indented line decides how the whole file indents, and every other indented line has to use the same character. Comment lines and blank lines don't count, because their indentation never matters.

```text
@if $door_open
    mira: It's open!
@else
→   mira: Still locked.
```

The first indented line uses spaces, so the tab (shown as `→`) on the last line is reported. Re-indent the file with one character: most editors have a command for converting tabs to spaces, or spaces to tabs. When `indent_style` in `.editorconfig` says which one the project uses, the help names it. The setting never makes a file that's consistent with itself an error; a style hint (PIB5304) covers that. Until it's fixed, a line indented with the other character still counts by its width, with a tab counting as one character.

### PIB1002

**A line that steps back out of a block has to line up with a block it's stepping back to.**

```text
@if $door_open
        mira: It's open!
    mira: Hm.
```

`mira: Hm.` is indented less than the line above, so it leaves the `@if` block, but four spaces lines up with no block above it: the `@if` is at zero and its block is at eight. Pibbles treats the line as part of the outer block, the one at zero. Indent it to match the block it belongs to: zero to come after the `@if`, or eight to be part of it.

### PIB1003

**Only some lines can have indented lines under them:** a block opener (`@if`, `@else`, `@once` and the others), an option (`->`) and an alternative (`- `). An indented line anywhere else is reported once, on the first line of the block, and the block's lines are read as if they weren't indented.

```text
@jump kitchen.leave
    mira: Bye!
```

Remove the indentation, or put the lines under a line that opens a block.

### PIB1004

**A block opener needs indented lines under it.** That covers `@if`, `@elif`, `@else`, the variations and `@actor`. A comment or a `///` line on its own doesn't count, since it doesn't run.

```text
@if $door_open
mira: It's open!
```

Indent the lines the opener controls. If it has nothing to do yet, put a placeholder line under it, or remove the opener.

### PIB1005

**`///` is reserved for notes to translators, which arrive with localization.** Until then, a `///` is an error wherever it appears on a line, so stories written now can't already be using it for something else, and a note at the end of a line is never taken for a comment. Four or more slashes, such as a `////////` banner, are an ordinary comment.

```text
/// Mira is joking here.
mira: I live in the walls.
@set $trust = 1 /// She trusts you now.
```

Write it as an ordinary comment for now: `// Mira is joking here.`

### PIB1006

**Only spaces and tabs indent.** Every other space counts as a space between the parts of a line, so a Japanese input method's full-width space (U+3000) or a no-break space (U+00A0) can separate a speaker's colon from its text. At the start of a line, though, blocks come from the indentation alone, and a space that looks like the one the editor indents with but isn't would hide the structure from anyone reading the file.

```text
-> Ask about the key
→→mira: It's under the mat.
```

The second line starts with U+3000 twice (shown as `→`), which doesn't indent. Pibbles still reads the line as indented by its width, so it stays under the option and the choice stays whole, and reports it once. Indent with spaces or tabs: Tab and Enter do it under every input method, while the space bar types U+3000 under a Japanese one.

A space at the start of a line isn't text either. Pibbles trims it from what the line shows, so a paragraph indent written that way, as Japanese prose does, never reaches the player. A text box that indents its narration does it for every line, in every language.

### PIB1007

**A file's text doesn't start with a byte-order mark.** Some editors save UTF-8 files with a few extra bytes at the start, the byte-order mark, and a program that reads the file as UTF-8 text removes them. If the character (U+FEFF) reaches Pibbles, the program that read the file didn't decode it, and every column on the first line would be one too high next to what an editor shows. It's invisible, so a story with one looks fine.

```text
﻿== kitchen.door
```

The line above starts with U+FEFF, which is invisible. Pibbles reads the rest of the line as usual, so this is the only problem reported. If you're writing a program that reads story files, decode them as UTF-8, for example with `File.ReadAllText` in .NET. If you're saving the file, choose UTF-8 without a byte-order mark.

### PIB1008

**A node's lines are steps, and a declaration isn't one.** In a node, `@var $door_open = false` would read as setting the variable each time the node runs, but a variable gets its starting value once, when a game starts. Variable declarations can also sit between nodes: at column 0, below a node's last line, with nothing after them but comments, blank lines and other variable declarations up to the next `==` line or the end of the file. Every other kind of declaration is part of the contract between the story and the game, and comes before a file's first node, where the game's programmers look for it. A file can hold only declarations.

```text
== kitchen.door
@var $door_open = false
mira: It's stuck.
```

Move a variable's declaration above the first `==` line or below the node's last line, and use `@set` to change its value in the node. Move any other declaration above the first `==` line, or into the file that holds the story's other declarations.

### PIB1009

**Everything a story shows or does belongs to a node.** Before a file's first node (`== name`), only `@prefix`, comments and declarations can appear.

```text
mira: Hello!

== kitchen.enter
```

Add a node header above the line, or move the line into an existing node.

### PIB1010

**Nesting stops at 64 levels.** Blocks, markup spans, the branches of conditional text, brackets, a call's arguments, `not` and `-` each add a level, and so does each operator in a chain such as `1 + 1 + 1`. A story that needs more is far past what a reader can follow. The limit also keeps every tool that reads a story, including a game loading one, from running out of stack on a file that nests without end. The message points at the first thing past the limit. Everything inside it is skipped, so it reports nothing more.

```text
@set $total = ((((…65 brackets in all…1…))))
```

Move the inner part into a node of its own and `@jump` or `@call` to it, or split an expression across lines with `@set`. This is separate from the style warning about [deep nesting](#pib5001), which fires at three.

### PIB1101

**A backslash makes the punctuation after it literal, in text and in quoted strings.** `\#` writes a `#` instead of starting a tag, and `\"` writes a quote inside quoted text. Only punctuation and symbols can follow a backslash, in any script (`\：` is fine). A letter, digit or space after one is an error, and so is a backslash at the end of a line, so that escapes like `\n` can be given a meaning later without changing any story.

```text
@set $path = "C:\Users\mira"
```

To show a backslash itself, write two: `"C:\\Users\\mira"`.

### PIB1102

**Text can look like a marker typed through an input method.** In the mode Japanese and Chinese prose is written in, an input method types its own punctuation for a marker key, and in text that punctuation can only be read as text, so Pibbles shows it as written. Where it has the shape of a marker, it's a warning, since the writer more likely meant the marker:

```text
・・ ここは後で直す
mira: 【b】粗体【/b】
mira: 待って｛w｝。
mira: こんにちは。 ＃thought
-> はい ＠if $met
```

The first line is narration, not a comment, so the player sees it. The others show their brackets, braces, `＃thought` and `＠if $met` as text, and the last option is always available. To mean the marker, type it half-width in the input method's direct mode: `//`, `[b]…[/b]`, `{w}`, `#thought`, `@if`.

The shapes are narrow, so ordinary punctuation stays quiet: two of `/ ／ ・ 、` at a line's start, with a space after `・` or `、` (so `・・・` is text); `［` around a markup name; `「b」` or `【b】` with a closing `「・b」` or `【/b】` for the same name later on the line (so `【公告】` is text); `｛` or `『` around what a point holds; `＃` and a letter when only tags follow; `＠if` or `＠once` after an option's text. Full-width letters count as their ASCII ones, so `｛ｗ｝` is reported too.

If it's meant as text, put a backslash before its first character, `\【b】粗体【/b】`, or turn the code off for the file in `.editorconfig` ([configuration](tooling.md#configuration)). A form that decides what a line or a token is, such as `＝＝` at a line's start or `＝` in an `@` line, is read as the marker and is an error instead ([PIB1106](#pib1106)).

### PIB1103

**A line has something I can't read where it is.** This is the general code, for leftovers that no more specific code describes: an extra word after a statement, a node header indented inside a block, and so on.

```text
@jump kitchen.leave now
```

Remove what's extra. If a word belongs to the next line, move it there.

In an option's text, an `@` followed by a letter starts the modifiers, so an `@` that belongs to the text is reported here too:

```text
-> Email me @home
```

Put a backslash before the `@`: `-> Email me \@home`.

A starting value or a parameter's default is a literal or a name, so an operator word (`and`, `or`, `not`) there is reported too:

```text
@var $ready: bool = not true
```

Write the value itself: `@var $ready: bool = true`. A condition is written where the story uses it, in `@if`.

### PIB1104

**Quoted text has to end with a `"` on the same line it starts on.** Everything after an opening `"` is part of the text until the closing one, so without it, the rest of the line becomes text too.

```text
@enter_room "kitchen on_exit=kitchen.leave
```

Add the closing `"` where the text should end: `@enter_room "kitchen" on_exit=kitchen.leave`. To put a quote inside quoted text, write `\"`.

### PIB1105

**A number is digits with at most one `.`, and a duration is a number followed by `s` or `ms`.** `3`, `0.5`, `.5`, `1.`, `0.5s` and `300ms` are all fine. Exponents (`1e5`) and digit separators (`1_000`) aren't supported, and anything written directly after a number, other than `s` or `ms`, is reported as part of it.

```text
@pause 2sec
```

Write `@pause 2s`.

### PIB1106

**Markers are typed half-width.** In the mode Japanese and Chinese prose is written in, an input method types its own form of a marker key: a full-width `＝` for `=`, `（` for `(`, `」` for `]`, `、` for `,`, `。` for `.`, `￥` for `$`, `“` for `"`. Inside `@` lines, `[…]`, `{…}`, an option's modifiers, an actor's lines and a tag's `#` and `:`, each one is read as the marker it stands for and reported once, so the rest of the line is still checked:

```text
@set ＄met ＝ true
@if has_item（“key”）
```

The first line reports `＄` and `＝`, and the second `（“` and `”）`, adjacent forms together. Each help gives the whole line typed half-width: `@set $met = true`. Switch the input method to direct input for the markers: the 半角/全角 key or 英数 on a Mac for Japanese, Shift for Chinese. Quoted strings, tag values, comments and display names are text, so their forms are never reported. The speaker prefix is the one marker typed either way ([text lines](language/reference.md#text-lines)).

At the start of a line, a header, statement or option marker typed this way still makes that line, since as text it would take the lines after it along:

```text
＝＝ kitchen.door
＠if $met
    mira: You came back.
ー＞ はい
```

Read as text, `＝＝` would leave every line below it outside a node, and `＠if` and `ー＞` would leave their bodies under a line that opens no block, running whatever the condition. Here each is read as `==`, `@` or `->`, and reported once. In a variation's block, `ー` or `－` before a space is read as an alternative's `-`. A line that really starts with one of these characters as text escapes it, which the help offers: `\＝＝ is a sign`. `ー` is a letter, so an arrow written `ー＞` escapes its `＞`.

### PIB1107

**A line is missing a part it needs,** such as the node name after `@jump`, `@call`, `==`, `@prefix` or `#was:`.

```text
@jump
```

Write the missing part: `@jump kitchen.leave`.

### PIB1108

**A number, or the number in a duration, can be at most 79228162514264337593543950335** (about 7.9 × 10^28). Digits after the decimal point past what fits, about 28 in all, are rounded rather than reported.

```text
@set $big = 99999999999999999999999999999
```

Write a smaller number.

### PIB1201

**Tags are labels for the game, and they go at the end of a line,** after its text and an option's modifiers. A `#` followed by a letter always starts a tag, so text after one is reported.

```text
mira: I'm #winning today.
```

If the `#` is part of the text, put a backslash before it: `mira: I'm \#winning today.` The same goes inside markup and conditional text: `mira: [b]I'm #winning[/b]` is reported at the `#`, and written `mira: [b]I'm \#winning[/b]`. A `#` followed by anything other than a letter, as in `my #1 fan`, needs no escape.

### PIB1202

**A tag name holds only letters, digits and `_`, and starts with a letter.** A tag's value, after the `:`, can hold anything except spaces.

```text
-> Use the key  @if $has_key #show-disabled
```

Write `#show_disabled`, and declare it that way with `@tag`. The tag is left out of the line, so it isn't also reported as an unknown tag.

A `#` followed by a letter at the end of a line's text always starts a tag, so a word meant as text is reported here too:

```text
mira: Go #team!
```

Put a backslash before the `#`: `mira: Go \#team!`.

### PIB1203

**Some lines only take certain tags.** A node header only takes `#was:`, which records the node's old names, and `#was:` goes nowhere else. A variation block (`@sequence`, `@cycle`, `@once`) only takes `#id:`. A line takes one `#id:` at most, and a line that only changes a pose takes none, since a save never stops on it.

```text
== kitchen.fridge #thought
```

Put the tag on the line inside the node that it belongs to.

### PIB1204

**Tags go with a line, at its end.** A line that holds only tags, with no speaker and no text, has nothing for them to go with.

```text
mira: I AM YELLING NOW!!!
#cam:pan_left #anim:shake
```

Move the tags onto the end of the line they're for: `mira: I AM YELLING NOW!!! #cam:pan_left #anim:shake`. To send tags with a change of values and no line, put them after the parenthesis: `mira (mad): #anim:shake`.

### PIB1205

**A tag is reserved (`#id`, `#was`) or declared with `@tag`,** so the game knows to read it. A `#` followed by a letter always starts a tag, so a `#` that's part of the text is escaped. The help suggests the closest tag.

```text
@tag thought

Hm. #thougth
```

Fix the spelling, `#thought`, or declare the tag. If the `#` is part of the text, write `\#`.

### PIB1206

**A tag declared on its own (`@tag thought`) is a flag, which takes no value. A tag declared with a type (`@tag box: string`) needs one,** after a colon. A value may be empty (`#box:`) only if the type ends in `?`.

```text
@tag thought, box: string

Hm. #thought:deep
Hi. #box
```

Write `#thought` on its own, and give `#box` a value: `#box:phone`.

### PIB1207

**A tag that takes an enum takes one of its members,** so the game only ever receives values it knows.

```text
@enum box_style: phone, letter
@tag box: box_style

Hi. #box:fone
```

Use one of the members, `#box:phone`, or add the value to the enum.

### PIB1208

**A tag's value reaches the game as text,** so a tag that takes a value is either `string`, which accepts any value, or an enum, which accepts only its members. A `?` after the type also allows an empty value.

```text
@tag count: number
```

Use `@tag count: string`, or declare an enum with the values the tag can take and use that.

### PIB1301

**A line ID is a lowercase letter, then lowercase letters, digits and `_`.** IDs keep saves and translations attached to their lines, and they're used as file names for recorded voice lines, so they stay lowercase to work on every file system. You rarely type them: `pibbles ids` adds them.

```text
mira: Locked. #id:K7qp2x
```

Run `pibbles ids` to replace it with a new one, or fix it by hand. If a recording or a `#voice:` tag names the old ID, change it to the new one.

### PIB1302

**Every line a save can stop on has an ID:** text lines that show text, options, `@call` lines and variation blocks. IDs keep saves, translations and recordings attached to their lines through every edit, and `pibbles ids` writes them, so this is a warning: the story still plays, and CI's `--warnaserror` keeps lines without one out of a release. A line that has a mistake Pibbles can't read past isn't checked, since its ID may be there.

```text
mira: Locked.
```

Run `pibbles ids`, which gives the line an ID at its end: `mira: Locked. #id:k7qp2x`.

### PIB1303

**Each line ID is used once in the whole story,** since saves and translations find a line by its ID. Copying a line copies its ID, so this usually means a pasted line. The later one is reported, with where the first one is.

```text
mira: Locked. #id:k7qp2x
mira: Still locked. #id:k7qp2x
```

Delete the ID from the copy and run `pibbles ids` to give it a new one. Keep the ID on the line that was there first, so saves and translations stay with it.

### PIB1304

**A line ID is never the same as a node's name or one of its old names,** so a name always means one thing. Generated IDs never clash; this comes from an ID written by hand.

```text
== intro
mira: Hi. #id:intro
```

Delete the ID and run `pibbles ids` to give the line a new one, or write a different ID by hand.

### PIB1401

**Names you declare are single names:** actors, channels and their values, enums and their members, variables' types, commands, markup, icons, tags, functions and parameters. Only node names have dots, because the dots group nodes, and a leading dot makes a node name relative to the file's prefix.

```text
@enum rooms.kitchen: fridge, sink
```

Use a single name: `@enum kitchen_spots: fridge, sink`.

### PIB1402

**Each kind of name has one namespace, so each name is declared once per kind.** Two kinds can share a name, such as `@enum sfx` and `@command sfx`, because they're never used in the same place. The second declaration is reported, with where the first one is, and the first one is the one the story uses.

```text
@enum room: kitchen, cellar
@enum room: attic
```

Merge the two into one declaration (`@enum room: kitchen, cellar, attic`), or give one of them another name.

**Two `@var`s are two variables, so the fix for a variable is another name, never removing one.** Removing the second `@var` compiles, but then two places share one variable, and a value one of them sets carries into the other's scenes.

```text
@prefix kitchen

@var $attempts = 0
@var $attempts = 0
```

In a file with a `@prefix`, write the second as `$.attempts`, which is `$kitchen.attempts`. Otherwise, give it a name that says whose it is. If both places are meant to share the variable, declare it once and use it in both.

### PIB1403

**The values of one channel list, the channels in one actor's block, the members of one enum and the parameters of one declaration are all different.** The second of a pair is reported. That includes a value that `+=` adds to a channel that already has it.

```text
@channel pose
@actor mira
    name: Mira
    pose: happy, sad, happy
```

Remove the second `happy`. If it was meant to be another value, give it that name.

### PIB1404

**A name can't be a word Pibbles already uses where that name appears,** since the story couldn't tell the two apart. A command is written after `@`, so it can't be `if`; an actor can stand in a condition, so it can't be `true`. Each kind of name only avoids the words used in its own places, so `if` is fine as an icon or a pose. The [reserved words](language/reference.md#reserved-words) list them all, including a few kept for planned features.

```text
@command if()
```

Choose another name, such as `@command check_door()`.

### PIB1406

**A type is one of `bool`, `number`, `string`, `duration`, `node` and `actor`, or an enum declared with `@enum`.** Types go after a `:` in variables, parameters and tags, and after `->` in functions. The help suggests the closest type, if one is close.

```text
@enum position: left, right
@command show(at: postion)
```

Fix the spelling, `@command show(at: position)`, or declare the enum the type names.

### PIB1407

**A name's accented letters are single characters.** `é` can be one character, or `e` followed by a separate accent mark. The two look the same, but they're different names to the story, to the game's code and to saves, so Pibbles takes only the first: Unicode's composed form (NFC), which keyboards type. The separate form comes from pasting, such as a name copied from a macOS file name, and from some Vietnamese keyboards, which type tone marks separately.

**Nor do names and keywords hold half-width or full-width forms** (U+FF00 to U+FFEF). An input method in full-width alphanumeric mode types `ｇｕｉｄｅ` for `guide`: the letters look alike, but they're other characters, so without this check `ｇｕｉｄｅ` would be a name of its own and `@ｉｆ` an unknown command. Full-width letters, digits and `＿` have ASCII forms, so the help gives the name with them, and the name is read that way. Half-width katakana and Hangul are older forms of the ordinary ones with no fixed mapping, so they're reported and read as written; the half-width Hangul filler U+FFA0 is invisible.

Either is reported wherever an identifier is written: where a name is declared, where it's used, as a speaker or a speaker's value, in a tag, and as a keyword. The name is then read in its ordinary form where it has one, so the rest of the story is checked as if it were fixed.

```text
@var $café = false
@ｉｆ $met
```

In the first line `é` is `e` and U+0301: retype the name, or switch the keyboard to precomposed Unicode first. The second is typed in full-width letters: switch the input method to direct (half-width) mode for code. Text, display names and strings can hold any of these forms.

### PIB1501

**A node name in a `@jump`, a `@call`, `visits()` or a `node` argument names a node in the story,** in full or relative to the file's `@prefix`.

```text
@prefix kitchen

@if visits(.dor) > 0
```

Fix the spelling: `visits(.door)`. The help suggests the closest node, written relative if the name was.

### PIB1502

**Every node name is unique across the story, and so is every old name a node keeps in `#was:`.** The game starts nodes by name, and saves remember them, so one name can only ever mean one node. The second use is reported, with where the first one is.

```text
== kitchen.door
mira: Locked.

== kitchen.fridge #was:kitchen.door
mira: It hums.
```

`kitchen.door` names the first node, so it can't also be an old name of the second. Rename one of them. If a node was renamed and another node now has its old name, the old name has to go: keep `#was:` for names no node uses any more.

### PIB1503

**The story always uses a node's current name.** Old names in `#was:` are for what's outside the story, such as saves and the game's code, so `@jump`, `@call`, `visits()` and `node` arguments use the current one, and old names never pile up in the script. An old name still reaches its node, so the story runs while a rename is half done, and `--warnaserror` keeps old names out of a release.

```text
@prefix kitchen

== .door #was:.front_door

@if visits(.front_door) > 0
```

Use the current name: `visits(.door)`.

### PIB1601

**`@prefix` sets the group name for a whole file, so it comes first, after nothing but comments.**

```text
@var $has_key = false
@prefix kitchen
```

Move `@prefix` above everything else. A second `@prefix` in the same file is [PIB1602](#pib1602) instead.

### PIB1602

**A file has one prefix at most,** because the prefix is what every relative name in the file (`.door`) is relative to. A second `@prefix` is reported wherever it appears, and the message names the line of the first one.

```text
@prefix kitchen

== .door
mira: Locked.

@prefix cellar
```

To keep nodes under two group names, split the file in two, each with its own `@prefix`. A node can also use its full name (`== cellar.stairs`) in a file whose prefix is something else.

### PIB1603

**A name starting with a dot is relative to the file's `@prefix`,** so in a file with `@prefix kitchen`, `.leave` means `kitchen.leave` and `$.attempts` means `$kitchen.attempts`. In a file with no prefix, there's nothing for it to be relative to.

```text
== .leave
mira: Onward!
```

Write the full name, `== kitchen.leave`, or add `@prefix kitchen` at the top of the file, above everything but comments.

### PIB2001

**An `@actor` or `@narration` block has one `name:`,** the name the player sees. A second one is reported on its own line, and the first one is used.

```text
@actor mira
    name: Mira
    name: Mira Okafor
```

Keep the name you want and remove the other line.

### PIB2002

**The character U+FFFC (the object replacement character) can't be in a line's text,** because Pibbles puts it in a line's text to stand for each icon, so that a game can find where every icon goes. If a line could contain one of its own, the game couldn't tell the two apart. The character is invisible in most editors, so it usually arrives from a copy and paste.

```text
mira: Press ￼ to look.
```

Delete the character. To show an icon, write `{icon interact}`.

### PIB2003

**A speaker's name and colon need something after them:** text to say, or values to set. A bare `mira:` is reported, since it's most likely unfinished.

```text
mira:
```

Write what Mira says, or `mira (happy):` to set her pose without a line. For a message box that shows only her name, write `mira: {w}`, which waits for the player and shows no text.

### PIB2004

**A line that starts with a name and a colon is spoken by that name,** so the name has to be an actor declared with `@actor`. A line that only happens to look like that, such as narration starting with `Note:`, needs its colon escaped, so it's never quietly shown as narration when a speaker was meant, or the other way round.

```text
Note: the door is locked.
```

If it's narration, escape the colon: `Note\: the door is locked.` If it's a speaker, fix the spelling, or declare the actor. The help suggests the closest actor, if one is close.

A full-width colon starts a speaker the same way, so `他说：“你好。”` is reported too, and its help escapes the colon as written: `他说\：“你好。”`.

### PIB2005

**A value in a speaker's parenthesis is one of the values its actor has,** in the channels the actor has. Narration's parenthesis, at the start of a line, takes narration's own values. The help suggests the closest one, lists them all, or says which channel the speaker dropped when the value belongs to it.

```text
@channel pose
@actor mira
    name: Mira
    pose: neutral, smug

mira (smirk): I knew it.
```

Use one of the actor's values, `mira (smug):`, or add the value to the actor's channel with `pose += smirk`. If a narration line that starts with a parenthesis and a colon is plain text, such as `(Meanwhile): …`, put a backslash before the `(`: `\(Meanwhile): …`. With full-width punctuation it's the same: `\（Meanwhile）：…`.

### PIB2006

**A speaker's parenthesis is a list of values,** names separated by commas, so a parenthesis that holds anything else, before a colon, is reported rather than shown as narration. Directions for how a line is said, such as who it's said to, belong in a `//` comment above it.

```text
mira (to Rex): Fine.
```

Write the direction as a comment, `// To Rex.`, and the line as `mira: Fine.` If the line is narration, escape the colon: `Breakfast (served daily)\: eggs.` Narration's own parenthesis, at the start of a line, is read the same way, so `(to the room): Fine.` is reported too. So are the full-width forms, `mira（to Rex）：Fine.`, whose help escapes the colon as written: `mira（to Rex）\：`.

### PIB2007

**A speaker's colon has a space after it.** Without one, the line is narration, which is rarely what's meant after an actor's name, so it's reported as a warning.

```text
mira:Hi.
```

Add the space, `mira: Hi.`, or escape the colon if the line really is narration: `mira\:Hi.` Names that aren't actors, as in `Time:3pm`, are never reported. A full-width colon needs no space, so `mira：Hi.` is a speaker.

### PIB2008

**Between an actor's values and the colon there's nothing else,** so a second parenthesis or a word there is reported rather than shown as narration. A line with a colon much later, such as `mira (mad) leaves the room: she said.`, is narration and isn't reported.

```text
mira (mad) shake: Fine.
```

Write the direction as a comment, `// Shaking.`, and the line as `mira (mad): Fine.` To set both values, put them in one parenthesis: `mira (mad, shake): Fine.` If the line is narration, escape the colon: `mira (mad) shake\: Fine.`

### PIB2009

**A line sets one value of each channel.** A second value of the same channel is reported, since a speaker has one pose, one effect and one camera move at a time.

```text
@channel pose: neutral, happy, sad
@actor mira
    name: Mira

mira (happy, sad): Both at once?
```

Keep the one you mean: `mira (happy): …`. Values of different channels go together, `mira (happy, shake):`, in any order.

### PIB2010

**A value belongs to one channel of a speaker,** so a line can name it without naming its channel. A value that two of a speaker's channels share is reported where the second is declared, in `@channel` or in an actor's block.

```text
@channel pose: neutral, none
@channel effect: still, none
```

Give one of them another name, such as `no_effect`, or drop the value from the speaker that doesn't need it.

### PIB2011

**An actor's block can only change channels the story declares with `@channel`,** so a typo never makes a channel of its own. The help suggests the closest declared channel.

```text
@channel pose
@actor mira
    name: Mira
    pos: happy
```

Write the channel's name, `pose: happy`, or declare the channel with `@channel pos`.

### PIB2012

**Narration is declared once.** `@narration` and its block say what narration has: the channels its lines can set, and the name shown with them. A second block is reported, since two blocks could say different things.

```text
@narration
    no pose
@narration
    name: Narrator
```

Merge the two into one block:

```text
@narration
    name: Narrator
    no pose
```

### PIB2014

**A speaker's values go in parentheses,** so a word between an actor's name and the colon is reported rather than shown as narration. It's a warning, because the line may be narration that happens to start with an actor's name. A line with more than one word before the colon, such as `mira is happy: Hi.`, is narration and isn't reported.

```text
mira happy: Hi.
```

Put the value in parentheses, `mira (happy): Hi.`, or escape the colon if the line really is narration: `mira happy\: Hi.` Names that aren't actors are never reported.

### PIB2101

**An option's text is shown in a menu, so it can't pause, change speed or run commands.** `{w}`, `{pause}`, `{page}`, `{speed}` and `{@command}` belong in the lines under the option, which run after it's picked. Markup, `{$variables}`, icons, `{br}` and `{if}` are all fine in option text.

```text
-> Knock{w} and wait
```

Move the pause into the option's body:

```text
-> Knock and wait
    {w}
```

### PIB2102

**An option with no text shows up as an empty choice,** which is usually a forgotten line. It's information, not an error: the story runs, and the game decides what an empty option looks like, so a project that uses empty options on purpose can turn this off.

```text
->
    mira: Hm.
```

Write what the player picks after the `->`: `-> Think about it`.

### PIB2201

**`@elif` and `@else` continue an `@if`, so they come right after its block, at the same indentation.** Comments between them are fine. Anything else in between ends the `@if`, and so does an earlier `@else`. The statements under a stray `@elif` or `@else` are still read, as part of the block around it.

```text
@if $door_open
    mira: It's open!
mira: Hm.
@else
    mira: Still locked.
```

Move the clause up to just after the `@if` block, or indent it to match the `@if` it belongs to.

### PIB2202

**A block opener has no `:`.** The keyword (`@if`, `@elif`, `@else`, `@sequence`, `@cycle`, `@once` or `@actor`) already says a block follows. The block under the line still belongs to it, so this is the only problem reported.

```text
@if $door_open:
    mira: It's open!
```

Remove the `:`: `@if $door_open`.

### PIB2203

**A condition is `true` or `false`.** There's no "truthy" value: `0`, empty text and every other value are neither, so the story says which question it's asking.

```text
@var $attempts = 0

@if $attempts
```

Write the comparison: `@if $attempts > 0`.

### PIB2301

**A variable's name starts with `$` wherever it's written,** in `@var` and `@set` as much as in an expression. A name without the `$` is read as the variable the line means, so the rest of the line is still checked, and the help writes the line out with the `$` in place.

```text
@var door_open = false
```

Write `@var $door_open = false`.

### PIB2302

**A variable is declared with `@var` before the story uses it.** Variables hold what the story decides, and saves keep them, so every one is declared once, with its starting value.

```text
@var $has_key = false

@if $has_kye
```

Fix the spelling, or declare the variable.

### PIB2303

**A value has the type of what it's for:** a variable keeps the type it's declared with, a parameter's default has the parameter's type, and `@pause` takes a duration. A number works where a duration is expected, as seconds.

```text
@var $has_key = false

@set $has_key = 3
```

Use a value of the right type: `@set $has_key = true`. `+=` and `-=` keep the variable's type too, so `@set $count += 1s` is reported when `$count` is a number.

### PIB2304

**A variable that starts as a name has its type written out,** as in `@var $where: position = left`. A name like `left` could be a member of any enum, an actor or a node, and if the type came from the name, declaring a new name somewhere else could quietly change what the variable holds. When the name belongs to exactly one type, the help writes the declaration out with it.

```text
@enum position: left, right
@var $where = left
```

Write the type after the variable: `@var $where: position = left`.

### PIB2401

**A statement that always leaves its block, `@jump`, `@end` or `@return`, means nothing after it in that block runs.** An `@if` whose every branch leaves, `@else` included, counts too. Conditions are never worked out, so the check only goes by which statements are there: a choice or a variation never counts, since a choice is skipped when no option is available. Only the first line that never runs in a block is reported.

```text
@jump kitchen.leave
mira: Wait!
```

Remove the line, or move it above the `@jump`. If it should only run sometimes, put the `@jump` in an `@if`.

### PIB2402

**A condition that is never true means the lines under it never run.** It's reported for an `@if` or `@elif` whose condition is only constants: `false`, `not true`, `1 > 2`, `false and $x`. A condition that reads a variable or calls a function can change, so it's not reported, unless `and` settles it: `false and $x` and `$x and false` are never true, whatever `$x` is.

```text
@if false
    mira: This never runs.
```

Remove the lines, or write a condition that can change.

### PIB2403

**A condition that is always true means the branches after it never run.** It's reported for an `@if` or `@elif` whose condition is only constants, such as `true`, `1 == 1` or `$x or true`, when an `@elif` or `@else` follows. An `@if true` with nothing after it isn't reported, since no line is left out.

```text
@if true
    mira: This always runs.
@else
    mira: This never runs.
```

Remove the branches after it, or write a condition that can change.

### PIB2501

**A `@sequence` or `@cycle` block holds only alternatives, each starting with `- `.** The block picks one alternative each time it's reached, so a line without a `- ` has no alternative to belong to. It's reported once per block, and each such line is read as an alternative of its own. `@once` is different: it holds ordinary lines.

```text
@cycle
    mira: Hm.
    mira: Huh.
```

Start each alternative with `- `: `- mira: Hm.`

### PIB2502

**After `- ` comes a single line: dialogue, narration, `@set`, a jump, `@pause` or a command.** A line that opens a block of its own, such as `@if`, a variation or an option, can't follow `- `, because its block and the alternative's continuation would be the same lines. The opener is still read with its block, so nothing else is reported.

```text
@cycle
    - @if $has_key
        mira: I could use the key.
```

Put the `-` on its own line, and the opener on the indented line below it:

```text
@cycle
    -
        @if $has_key
            mira: I could use the key.
```

### PIB2601

**A command's unnamed arguments come first, in order, then its named ones (`name=value`), then `wait` or `nowait`.** Named arguments can go in any order among themselves.

```text
@show at=left mira
```

Write `@show mira at=left`.

### PIB2602

**A call's `(` touches its name:** `has_item("key")`. With a space, I read the name and the brackets as two separate things. Where only a call makes sense, as in a condition or an `@set`, the space is reported. In a command's arguments, a space really does separate two arguments: `@give item ("key")` passes `item` and `"key"`.

```text
@if has_item ("key")
```

Remove the space: `@if has_item("key")`.

### PIB2603

**A command's arguments are separated by spaces, so an operator inside one needs brackets, and so does a minus sign.** Without them, `@shake_screen -1` could also be read as two things.

```text
@shake_screen -1
```

Write `@shake_screen (-1)`. A negative value elsewhere, as in `@set $x = -1`, needs no brackets.

### PIB2604

**A command is declared with `@command` before the story uses it,** since the game has to carry out every command the story uses. The help suggests the closest command. For `@wait`, which is now `@pause`, it suggests `@pause`.

```text
@command shake_screen(strength: number = 1)

@shak
```

Fix the spelling, or declare the command.

### PIB2605

**An argument has the type of the parameter it's for.** Arguments without a name fill the parameters in order, and named ones (`at=left`) fill the parameter they name. Each is read against its parameter's type, so a bare name like `cellar` is looked up among that type's values. A number also works where a duration is expected, as seconds.

```text
@function has_item(id: string) -> bool

@if has_item(3)
```

Use a value of the parameter's type. Here `id` is text, so quote it: `has_item("3")`. The help lists what the type takes.

### PIB2606

**Only commands declared `inline` can go inside a line's text.** Loading a save made during a line shows the line again from the start, so its inline commands run again. `inline` marks the commands that are harmless to repeat, like a screen shake or a sound. Anything else runs once, on its own `@` line.

```text
@command give_item(name: string)

Here you go.{@give_item "key"}
```

Put the command on its own line, before or after the text: `@give_item "key"`. If repeating it really is harmless, declare it `inline`.

### PIB2607

**A call or command has at most as many arguments without a name as it has parameters.** The extra arguments are marked.

```text
@function has_item(id: string) -> bool

@if has_item("key", "lamp")
```

Remove the extra arguments. To check two items, call the function twice: `has_item("key") and has_item("lamp")`.

### PIB2608

**A named argument names one of the parameters** of the command or markup it's given to. The help suggests the closest parameter.

```text
@command show(who: actor, at: position = left)

@show mira att=left
```

Fix the name: `@show mira at=left`.

### PIB2609

**Every parameter without a default needs an argument,** in order or by name. A parameter with a default (`distance: number = 1`) can be left out.

```text
@function near(who: string, where: string, distance: number = 1) -> bool

@if near("mira")
```

Add the missing arguments in order: `near("mira", "door")`. For a command or markup, they can also be given by name: `@move mira to="door"`.

### PIB2610

**Each parameter gets one value.** An argument without a name fills the next parameter, so naming that parameter again gives it a second value.

```text
@command show(who: actor, at: position = left)

@show mira who=rex
```

Remove one of them: `@show rex`.

### PIB2611

**A function is declared with `@function` before the story calls it,** since the game has to provide every function the story uses. `visits()` is the one function built into Pibbles.

```text
@function has_item(id: string) -> bool

@if has_iten("key")
```

Fix the spelling, or declare the function, so the game knows to provide it.

### PIB2612

**Parameters with a default come after the ones without,** so the arguments without names always fill the required parameters, in order.

```text
@command shake(strength: number = 1, duration: duration)
```

Move the parameters that have defaults to the end: `@command shake(duration: duration, strength: number = 1)`.

### PIB3001

**Every `(` needs a `)` on the same line.** The message points at the `(` that's still open.

```text
@if has_item("key"
```

Add the `)` where the brackets should close: `@if has_item("key")`.

### PIB3002

**Comparisons don't chain.** In some languages `$a < $b < $c` means "`$b` is between `$a` and `$c`", and in others it quietly compares `true` or `false` with `$c`. Pibbles asks you to say which you mean.

```text
@if 0 < $bravery < 3
```

Write each comparison out and join them with `and`: `@if 0 < $bravery and $bravery < 3`. If you really mean to compare the result of one comparison, put it in brackets: `@if ($a < $b) == $c`.

### PIB3003

**Each operator works on certain types,** and values never change type to fit one. `<` compares numbers or durations, `+` adds numbers or durations, or joins text, and `and`, `or` and `not` take `true` or `false`. The [operator types](language/reference.md#operator-types) list every combination.

```text
@var $name = "Sam"

@if $name < "Tom"
```

Text isn't ordered, so compare it with `==` or `!=`. To show a number in text, put it in the line as `{$count}` rather than adding it to text with `+`.

### PIB3004

**A bare name is a member of an enum, an actor or a node, so it only goes where one of those is expected:** an argument, a variable's value, or the other side of `==` or `!=`. Anywhere else, such as a whole condition or next to `+` or `and`, it has no type to be read against.

```text
@var $has_key = false

@if has_key
```

Variables start with `$`: `@if $has_key`. Text goes in quotes: `has_item("crowbar")`.

### PIB3005

**A bare name is one of the values of the type expected where it appears:** a member of the enum, a declared actor, or a node. The help suggests the closest value, or lists the enum's members.

```text
@enum position: left, right

@var $where: position = lfet
```

Fix the spelling, `left`, or add the member to the enum.

### PIB3006

**A bare name is read against the type on the other side of `==` or `!=`,** so two bare names have no type between them, and `left` could be a member of any enum.

```text
@if left == right
```

Compare a variable, a function or another value with the name: `@if $where == left`.

### PIB3007

**Dividing by zero has no answer, so a story that does it gets 0 and a warning when it runs.** `/` and `%` both divide. This is reported when the right side is a constant that comes to zero: `0`, `0s`, or `(1 - 1)`. A divisor that depends on a variable or a function isn't checked here; if it's zero when the story runs, the result is 0 and the game receives a warning.

```text
@var $total = 10

== shop.till
@set $total = $total / 0
```

Divide by something that isn't zero. If you meant to guard against a zero that can happen, check it first: `@if $count > 0`.

### PIB3009

**A number holds up to about 7.9 × 10^28, positive or negative, so a bigger result is clamped to the largest or smallest number it can hold, and the game receives a warning when it runs.** This is reported when both sides of `+`, `-`, `*` or `/` are constants and the result is out of range. Only the operation that overflows is reported, not the ones built on it. A result that depends on a variable or a function isn't checked here. A single number too large to write is [PIB1108](#pib1108).

```text
@var $total = 10

== shop.till
@set $total = 99999999999999999999999999 * 99999999999999999999999999
```

Use smaller numbers.

### PIB3101

**A markup span closes on the same line it opens on,** with `[/name]`. It also has to close inside the same conditional branch: a span opened inside `{if}…{/if}` closes before the branch ends, and one opened outside closes outside. An unclosed span is treated as running to the end of the line, or of its branch.

```text
mira: That's [clue]the master key.
```

Close it where the styling should end: `mira: That's [clue]the master key[/clue].`

A comment runs to the end of its line, so a `[/clue]` written after a `//` is part of the comment and doesn't close the span. The help says so when the line has a comment.

### PIB3102

**Spans close innermost first,** like brackets: `[b][i]…[/i][/b]`, never `[b][i]…[/b][/i]`. The span that was opened last has to close first. The close is still read as closing both, so nothing else is reported.

```text
mira: [b][i]Both.[/b][/i]
```

Swap the closes: `mira: [b][i]Both.[/i][/b]`.

### PIB3103

**A `[/name]` has to close a span that's open at that point.** Spans don't cross conditional branches, so a close inside `{if}…{/if}` can't close a span opened before it.

```text
mira: That's it.[/b]
```

Remove the close, or add the `[b]` it belongs to. If the brackets are meant as text, escape the first one: `\[/b]`.

### PIB3104

**Markup is built in (`b`, `i`, `u`, `s` and `color`) or declared with `@markup`,** since the game styles every span the story uses. The help suggests the closest markup. Speed isn't built-in markup: unless the host declares its own `@markup speed`, the old `[speed 0.5]…[/speed]` is reported with the help "Did you mean `{speed}`?"

```text
@markup clue

That's [clu]the key[/clu].
```

Fix the spelling, `[clue]…[/clue]`, or declare the markup.

### PIB3201

**Curly braces hold a point:** `{$variable}`, `{function()}`, `{@command}`, or one of `{w}`, `{pause d}`, `{page}`, `{br}`, `{speed}`, `{icon name}` and `{if}`. Anything else is reported, including a bare name, which may get a meaning in a later version.

```text
mira: Hi, {name}.
```

Write `{$name}` for a variable, or `{name()}` for a function. If the braces are meant as text, escape the first one: `\{name}`.

`{p}` is reported here too, since the page break is `{page}`. The help says so, and for `{p 0.5}`, which reads as a pause, it also offers `{pause 0.5}`.

```text
mira: First page.{p}Second page.
```

Write `{page}`.

### PIB3202

**Some points take no value.** `{w}` waits for the player, `{page}` breaks the page and `{br}` breaks the line, so there is nothing for a value to say. A time belongs to `{pause}`.

```text
mira: Locked.{w 0.5} Of course it's locked.
```

Write the time with `{pause}`:

```text
mira: Locked.{pause 0.5} Of course it's locked.
```

For `{page}` and `{br}`, remove the value. A point that does take a value, such as `{speed 2}`, reports a second value as an unexpected one instead.

### PIB3203

**An icon is declared with `@icon`,** since the game draws every icon the story uses. The help suggests the closest icon.

```text
@icon interact

Press {icon interct}.
```

Fix the spelling, `{icon interact}`, or declare the icon.

### PIB3204

**Text shows text, numbers and actors' names.** A number is formatted for the player's language, and an actor shows their display name. Other values, such as `true` and `false`, enum members, nodes and durations, aren't words a player should see, so text that depends on them chooses its words with `{if}`.

```text
@var $has_key = false

You have the key {$has_key}.
```

Write the words for each case: `You {if $has_key}have{else}don't have{/if} the key.` A function that returns text works too.

### PIB3205

**A speed or a pause has to be more than zero,** because a speed of zero would never show the next character, and a pause of nothing or less does nothing. This covers the value in `{speed x}`, `{pause d}` and `@pause d`, when it's a constant: a literal, or arithmetic on literals, such as `0`, `0s`, `(-1)` or `(0.5s - 1s)`. A value that depends on a variable or a function call isn't checked here: if it isn't more than zero when the story runs, that speed or pause is skipped with a warning.

```text
mira: Wait.{pause 0} What?
```

Write a pause longer than zero, like `{pause 0.5}`, or remove it. For a speed, write one above zero, like `{speed 0.5}`, or `{speed}` to return to the player's setting.

### PIB3301

**A `{`, a `[` or an `{if}` has to close on the same line,** with `}`, `]` or `{/if}`. The message points at the opener that's still open.

```text
rex: {if $bravery > 2}Maybe stop hitting it?
```

Add the closer where it belongs: `rex: {if $bravery > 2}Maybe stop hitting it?{/if}`.

A comment runs to the end of its line, so a closer written after a `//` is part of the comment and doesn't close anything. The help says so when the line has a comment.

### PIB5001

**Lines nested more than three blocks deep are hard to follow,** and a choice deep inside other blocks gets lost. `@if`, options and variation blocks each count as a block. Only the first line of each block past the limit is reported. `pibbles_max_nesting` in `.editorconfig` sets the limit.

```text
-> Open the door
    @if $a
        @if $b
            -> Look closer
                This line is four blocks deep.
```

Move the inner part into a node of its own and `@call` it, or combine the conditions: `@if $a and $b`.

### PIB5002

**An option whose body runs longer than fifteen lines pushes the choice's other options out of sight,** so the choice can't be read as a whole. Blank lines and comments don't count. `pibbles_max_option_body` in `.editorconfig` sets the limit.

```text
-> Listen at the door
    (sixteen lines of story)
-> Leave
```

Move the body into a node of its own, and `@jump` to it from the option.

### PIB5003

**The same speaker saying the same text in three places is translated, and maybe recorded, three times.** A node with the line in it is translated and recorded once. Narration counts too. `pibbles_min_repeated_lines` in `.editorconfig` sets how many places it takes.

```text
== room.a
mira: This exact line appears in several nodes.

== room.b
mira: This exact line appears in several nodes.

== room.c
mira: This exact line appears in several nodes.
```

Put the line in a node of its own, such as `common.shared_line`, and `@call` it from each place.

### PIB5004

**A raw color used in two places usually means something,** such as a clue or a thought. A named markup says what it means, and the game can restyle it in one place. Colors that differ only in capital letters count as the same. `pibbles_min_repeated_colors` in `.editorconfig` sets how many places it takes.

```text
This line marks [color "#ff8800"]a phrase[/color] in orange.
This line marks [color "#ff8800"]another phrase[/color] the same way.
```

Declare a markup that says what the color means, such as `@markup clue`, ask whoever programs the game to style it, and use `[clue]…[/clue]` in each place.

### PIB5101

**A value set by a line with no text, and set again in its channel before any line shows, does nothing:** nobody sees the first one. Other channels keep what they were set to. It's only reported when that's certain, with nothing but lines, `@set` and `@pause` between the two. A command, a call or a choice might change a value, so after one nothing is known.

```text
mira (sad):
mira (happy): The silent change above is never seen.
```

Remove the value nobody sees.

### PIB5102

**Setting a value the actor already has in that channel does nothing.** It's only reported when that's certain, with nothing but lines, `@set` and `@pause` between the two. A command, a call or a choice might change a value, so after one nothing is known.

```text
mira (happy): This line sets the pose.
mira (happy): The pose on this line changes nothing.
```

Leave the value out: `mira: …`.

### PIB5103

**A wait at the very end of a line does nothing,** since the line already waits for a click. A timed pause at the end of a line is fine, since it still delays auto mode.

```text
This line waits for a click that happens anyway.{w}
```

Remove the `{w}`.

### PIB5104

**A wait just before `{page}` does nothing,** since the page break already waits.

```text
This line waits twice here.{w}{page}New page.
```

Remove the `{w}`.

### PIB5105

**Two timed pauses side by side could be one.**

```text
This line pauses{pause 0.2}{pause 0.3} in two steps.
```

Write one pause: `{pause 0.5}`. When the durations aren't plain numbers, the message is all it says.

### PIB5106

**An empty span does nothing,** since there is no text for it to style.

```text
This line has an empty span: [b][/b]
```

Remove the span.

### PIB5107

**A span inside another one just like it changes nothing.** Spans are alike when they have the same name and the same arguments, so a `[color]` inside a different color isn't reported.

```text
This line is [b]bold and [b]still just bold[/b][/b].
```

Remove the inner span and its closing tag.

### PIB5108

**Two like spans side by side could be one.** Spans are alike when they have the same name and the same arguments.

```text
This line is [b]split into[/b][b] two spans[/b].
```

Join them into one span: `[b]one span[/b]`.

### PIB5109

**An `@if` or `{if}` whose branches are all the same makes no difference,** so the condition is only noise. It needs an `@else` or `{else}`, since without one the branch differs from showing nothing. Indentation, line IDs, blank lines and comments don't count as differences. An `@if` whose branches hold an `@once`, `@sequence` or `@cycle` block or an `@once` option is not reported, since each copy keeps its own count and one merged copy would share a single one.

```text
@if $a
    This line appears either way.
@else
    This line appears either way.
```

Keep one copy of the branch, without the condition.

### PIB5110

**Reaching the end of a node returns,** so `@return` as its last line does nothing. An `@return` earlier in a node, such as inside an `@if`, is fine.

```text
== common.shared
This line is shared.
@return
```

Remove the `@return`.

### PIB5111

**A prefix is a full node name, so a dot at its start does nothing.** `@prefix .kitchen` works just like `@prefix kitchen`: `.door` still means `kitchen.door`. It's reported so the file reads the way it works, but it's never an error.

```text
@prefix .kitchen
```

Remove the dot: `@prefix kitchen`.

### PIB5201

**A condition is already true or false,** so comparing it with `true` or `false` only makes it longer.

```text
@if $has_key == true
@if $has_key == false
```

Write `@if $has_key` and `@if not $has_key`.

### PIB5202

**`+=` and `-=` say "change this by"** more briefly than writing the variable twice. They work on numbers, durations and text.

```text
@set $attempts = $attempts + 1
```

Write `@set $attempts += 1`.

### PIB5301

**A line too long to read in one go** tires the player. Markup and pacing don't count, conditional text counts its longest branch, and a value shown with `{…}` counts nothing, since its length isn't known. A line counts its longest page, so `{page}` splits it. `pibbles_max_message_length` (300) in `.editorconfig` sets the limit.

```text
mira: This line keeps going and going, well past the point where it fits comfortably in a text box…
```

Split it into two lines, or into pages with `{page}`, which keeps one message and one voice clip.

### PIB5302

**An option too long to read in one go** crowds the choice. Markup and pacing don't count, and a value shown with `{…}` counts nothing, since its length isn't known. `pibbles_max_option_length` (80) in `.editorconfig` sets the limit.

```text
-> This option is written as a full sentence that explains everything that will happen if it's picked
```

Shorten it to what the player picks, and let the lines after it say the rest.

### PIB5303

**Names are written in `snake_case`:** nodes, actors, channels and their values, variables, enums and their members, commands, markup, icons and functions. A display name such as `name: Mira` is what the player sees, so it's written any way. Only the place a name is declared is reported.

```text
@actor Mira
@var $HasKey = false
== Kitchen.FrontDoor
```

Rename it now, before saves, scenes or the game's code depend on it: `mira`, `$has_key`, `kitchen.front_door`. A name the game's code already uses needs care, since the code has to change with it.

### PIB5304

**Every block in a file indents by the same width,** so the structure reads the same everywhere. When `.editorconfig` sets `indent_size`, blocks indented with spaces follow it; otherwise the file's first block sets the width. A file indented with a different character than `indent_style` asks for is reported once. Mixing tabs and spaces in one file is a mistake of its own (PIB1001).

```text
@if $a
    This block is indented four spaces.
@if $b
  This block is indented two.
```

Indent the block like the rest of the file. Most editors can re-indent a selection for you.

### PIB5305

**Speakers are written `name (a, b):`,** with one space before the values, a comma and a space between them, none inside the parentheses and none before the colon. Any spacing works, but one form keeps a script easy to scan.

```text
mira(happy): This line has no space before the values.
mira (happy,shake): This line has no space after the comma.
mira : This line has a space before the colon.
```

Write `mira (happy):`, `mira (happy, shake):` and `mira:`.

A speaker with a full-width colon keeps its punctuation's width, with no spaces: `mira（happy、shake）：`. The colon decides, so `mira（happy）:` is tidied to `mira (happy):`.

### PIB5401

**A variable nothing in the story uses is dead weight.** Setting it counts as using it, since the game's code may read it. The game's vocabulary, such as commands, markup and actors, isn't checked: some of a toolbox going unused is normal.

```text
@var $old_flag = false
```

Remove the `@var`, or use the variable.

## With extensions

Codes that arrive with the [grammar extensions](language/design.md#grammar-extensions) and later tiers ([roadmap](roadmap.md#feature-tiers)).

| Code | Arrives with | Default | Example message |
| --- | --- | --- | --- |
| PIB1701 | Release manifests | Error | Saves from 1.0 at `k7qp2x` have nowhere to go. Add `#was:k7qp2x` to a line, or a migration. |
| PIB1702 | Release manifests | Warning | Saves from 1.0 at `h8ya3k` resume after the new `@set $has_key` above it. Add a migration for 1.0 if they need it. |
| PIB1703 | Migrations | Error | `migrate.a` and `migrate.b` both claim `k7qp2x` with equally specific claims |
| PIB1704 | Migrations | Error | `#migrates:cellar.old_subplt` matches nothing in any recorded release |
| PIB1705 | Release manifests | Warning | Saves from 1.0 at `k7qp2x` resume in `cellar.stairs`, which `kitchen.door` no longer leads to |
| PIB1706 | Release manifests | Warning | Variable `$HasKey` shipped in 1.0 no longer exists. If it was renamed, add `#was:$HasKey` to its `@var`. |
| PIB1801 | Drafts | Warning | `kitchen.door` jumps to the draft node `kitchen.new_scene`, which release builds leave out |
| PIB2013 | Personas | Error | Actor `rex` declares persona `stranger` twice |
| PIB3008 | `random()` | Error | `random()` can't be used in inline text, because it would roll again when a save loads. Roll it into a variable with `@set` first. (The same code covers terms, option conditions and persona conditions.) |
| PIB3401 | Terms | Error | Term `they` refers to itself through `them` |
| PIB4001 | Localization (Phase 5) | Error | Translation `es` drops the effect `{@sfx door_rattle}` |
| PIB4002 | Localization (Phase 5) | Warning | Translation `es` is stale: the source text changed |
| PIB4101 | Voice tooling (stretch) | Info/Warning | Recording for `k7qp2x` may be out of date: 'teh' → 'the' |
| PIB5005 | Terms | Hint | This same `{if}…{/if}` is written in 2 places. |
| PIB6001 | Spell checking (Phase 6) | Info | Unknown word `Mirra`. Did you mean `Mira`? |
