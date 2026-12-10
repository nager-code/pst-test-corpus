# PST test corpus

Outlook data files (PST) for testing programs that read, copy, change or check them: files as they should be, files
the format allows but whose content trips programs that trust it, and files damaged in one way each. Every file comes
with what a careful program should do with it, in [`manifest.json`](manifest.json) for programs and in
[`CASES.md`](CASES.md) for people.

Most of the cases come from hardening [OutlookPst](https://github.com/nager-code/OutlookPst): each is something a reader,
a copier or an updater got wrong, or could have. A file of a few kilobytes that claims a value of 4 GB, B-tree pages
and subnode lists that point to themselves, folders that are each other's parents, a mail attached in itself, a
block two nodes use but counted as used by one, an allocation map that calls the space in use free, names that leave
the folder they are written to.

The files hold nothing real: every mail, name and byte is made up by the generator in [`generator/`](generator).

## The files

| Folder | What is in it |
|---|---|
| [`files/sound/`](files/sound) | Files as they should be, Unicode and ANSI, with no, permutation and cyclic block encoding, and with the structures only many or large items bring. |
| [`files/hostile/`](files/hostile) | Files the format allows, with content that trips programs: names with control characters and path separators, folders 1,000 deep, mails attached 64 deep, 3,000 messages sharing one property context. |
| [`files/damaged/`](files/damaged) | Files that break the format, one damage each: the file as a whole, the node database (pages, blocks, lists of blocks, subnodes, maps, reference counts), heaps, tables and the name-to-ID map, and values. |

[`CASES.md`](CASES.md) lists the files and describes each.

## What a program should do

Each entry of `manifest.json` says:

| Field | Meaning |
|---|---|
| `path` | The file, from the root of the repository. |
| `kind` | `sound`, `hostile` or `damaged`. |
| `title`, `details` | What the file is; what it holds, or what is wrong with it and where. `where` gives offsets and block IDs where they help. |
| `expected` | What a careful reader, or a program that copies or changes the file, should do with it. |
| `open` | `yes`: the file opens (its header is read, its B-trees are found). `no`: it is refused. `either`: both are right. |
| `read` | What a reader meets reading everything the file holds (every folder, message, recipient, attachment, attached message and named property): `complete` (nothing to report), `damage` (damage it must report as such, and then go on with the rest or stop), `either`. |
| `hazards` | What a program that follows the file without checks runs into: `loop`, `recursion`, `memory` (an allocation the file asks for without having the bytes), `amplification` (work or output far beyond the size of the file), `overwrite` (a change in place writes over data in use), `terminal` (text that steers a terminal or forges lines), `path` (names that lead out of a folder when used as file names). |
| `affects` | What the case is for: `read`, `copy`, `change` (in place), `export`, `report`. |
| `spec` | The sections of MS-PST (or another specification) the case is about. |
| `base`, `origin` | The file it was made from, and how. |
| `format`, `encoding` | What the header says: `unicode` or `ansi`; `none`, `permute` or `cyclic`. Null when there is no readable header. |
| `size`, `sha256` | To check the file. |

"Damage it must report as such" means an error of the reader's own kind for a damaged file, not a crash, an
unrelated exception, an endless loop, a stack overflow or an allocation of gigabytes. Run tests over these files with
a time limit and a memory limit: some are made to make a program that trusts them loop or allocate without end. And
never write attachments or folders of these files to disk under their own names outside a test folder: some of the
names lead out of it.

A test over the whole collection, in outline:

```python
import json
manifest = json.load(open("manifest.json", encoding="utf-8"))
for case in manifest["files"]:
    result = read_everything(case["path"], timeout=60, memory_limit=1 << 30)   # your reader
    assert result.opened == (case["open"] == "yes") or case["open"] == "either"
    if result.opened and case["read"] != "either":
        assert result.reported_damage == (case["read"] == "damage")
    assert not result.crashed and not result.timed_out
```

## How the files are made

[`generator/`](generator) makes every file from code, with OutlookPst (a submodule in `external/OutlookPst`): it
writes the sound stores, then damages them by changing bytes (with the checksums made to fit, so that the damage is
the one described) or through the updater of OutlookPst (which keeps reference counts and maps right). Every value
that would change from one run to the next is fixed, so the generator makes the same bytes on every run and every
platform. It also reads every file with OutlookPst, with a time and memory limit, and checks that it opens, reads and
reports damage as the manifest says.

With the .NET 10 SDK:

```bash
git submodule update --init
```

```bash
dotnet run --project generator -c Release -- verify
```

`verify` makes every file anew and fails when one differs from `files/`, `manifest.json` or `CASES.md`, or when
OutlookPst does not read it as expected; the CI runs it on Linux and Windows. `generate` writes them. A new case is a
`Case` in one of the files of [`generator/Cases`](generator/Cases): an ID, what it is, what is expected, and how it is
made from a sound store.

## Real files elsewhere

The files here are small and made up. Files written by Outlook, which other projects test with:

| Files | Where |
|---|---|
| Mailboxes of the Enron set (Unicode, permutation encoding, up to 357 MB) | [intellekthq/enron-ferc-pst](https://huggingface.co/datasets/intellekthq/enron-ferc-pst) on Hugging Face |
| `dist-list.pst`, `passworded.pst`, `example-2013.ost` (4 KB pages, compressed blocks) | [java-libpst](https://github.com/rjohnsondev/java-libpst/tree/develop/src/test/resources) |
| `sample2.pst`, `test_ansi.pst` (ANSI), `submessage.pst` | [pstsdk](https://github.com/enrondata/pstsdk/tree/70701d755f52412f0f21ed216968e314433a324e/sourceCode/fairport/trunk/test) |
| `testPST.pst`, `testPST_variousBodyTypes.pst` | [Apache Tika](https://github.com/apache/tika/tree/94570fce6e541df5d830761cb584540d4612498c/tika-parsers/tika-parsers-standard/tika-parsers-standard-modules/tika-parser-microsoft-module/src/test/resources/test-documents) |

Their licenses are those of their projects.

## License

[MIT](LICENSE), for the generator and for the files.
