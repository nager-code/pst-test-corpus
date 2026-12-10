# The files

Written by `generator/`; do not change this file by hand. `manifest.json` has the same for programs.

**Open**: whether a careful reader opens the file. **Read**: what it meets reading everything the file holds: `complete` (nothing to report), `damage` (damage it must report, and then go on with the rest or stop), `either` (both are right). **Hazards**: what a program that follows the file without checks runs into.

## Sound

Files as they should be. Every reader reads them completely.

| File | What it is | Open | Read | Hazards |
|---|---|---|---|---|
| [`mixed`](#soundmixed) | A little of everything | yes | complete |  |
| [`mixed-permute`](#soundmixed-permute) | sound/mixed, blocks encoded by permutation | yes | complete |  |
| [`mixed-cyclic`](#soundmixed-cyclic) | sound/mixed, blocks encoded cyclically | yes | complete |  |
| [`mixed-ansi`](#soundmixed-ansi) | sound/mixed in the ANSI format | yes | complete |  |
| [`mixed-ansi-cyclic`](#soundmixed-ansi-cyclic) | sound/mixed in the ANSI format, blocks encoded cyclically | yes | complete |  |
| [`large`](#soundlarge) | Structures only many items bring | yes | complete |  |
| [`huge-attachment`](#soundhuge-attachment) | An attachment of 9 MB, on an XXBLOCK | yes | complete |  |

### sound/mixed

[`files/sound/mixed.pst`](files/sound/mixed.pst), 271,360 bytes, unicode, block encoding none.

Unicode PST, blocks not encoded. Inbox with "Invoice März" (unread; To Erica, Cc Bob; categories; invoice.pdf of 100,000 bytes on an XBLOCK and an empty empty.txt) and "Newsletter" (HTML body); Inbox/Projects with "Fwd: Original question", which has "Original question" attached, which has notes.txt ("inner"); Archive and Old, both empty; Sent Items with "Re: Plan 2027"; Contacts with Erica Mustermann; Calendar with "Review" on 2026-03-14 from 09:15 to 10:15 UTC; and Deleted Items, empty, which every store has. All mails are from Alice &lt;alice@example.com> and dated 2026-03-14 09:15 UTC.

Expected: Reads completely: 6 messages in 8 folders below the top of the store, with the content above.

Open: yes. Read: complete. For: read. Specification: MS-PST.

### sound/mixed-permute

[`files/sound/mixed-permute.pst`](files/sound/mixed-permute.pst), 134,144 bytes, unicode, block encoding permute.

The content of sound/mixed in Unicode, blocks encoded by permutation (NDB_CRYPT_PERMUTE, "compressible encryption", what Outlook writes by default). The heaps, tables and properties inside the blocks are those of sound/mixed.

Expected: Reads completely, and exactly like sound/mixed.

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.6, MS-PST 5.1, MS-PST 5.2.

Made from [`files/sound/mixed.pst`](#soundmixed).

### sound/mixed-cyclic

[`files/sound/mixed-cyclic.pst`](files/sound/mixed-cyclic.pst), 134,144 bytes, unicode, block encoding cyclic.

The content of sound/mixed in Unicode, blocks encoded cyclically (NDB_CRYPT_CYCLIC, "high encryption"), keyed by the low 32 bits of each block ID. The heaps, tables and properties inside the blocks are those of sound/mixed.

Expected: Reads completely, and exactly like sound/mixed.

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.6, MS-PST 5.1, MS-PST 5.2.

Made from [`files/sound/mixed.pst`](#soundmixed).

### sound/mixed-ansi

[`files/sound/mixed-ansi.pst`](files/sound/mixed-ansi.pst), 131,072 bytes, ansi, block encoding permute.

The content of sound/mixed in the ANSI format of Outlook 97 to 2002 (32-bit IDs and offsets), blocks encoded by permutation. The heaps, tables and properties inside the blocks are those of sound/mixed, except that the row indexes of tables take 2-byte row indexes, as the ANSI format has them.

Expected: Reads completely, and exactly like sound/mixed.

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.6, MS-PST 5.1, MS-PST 5.2.

Made from [`files/sound/mixed.pst`](#soundmixed).

### sound/mixed-ansi-cyclic

[`files/sound/mixed-ansi-cyclic.pst`](files/sound/mixed-ansi-cyclic.pst), 131,072 bytes, ansi, block encoding cyclic.

The content of sound/mixed in the ANSI format, blocks encoded cyclically. The heaps, tables and properties inside the blocks are those of sound/mixed, except that the row indexes of tables take 2-byte row indexes, as the ANSI format has them.

Expected: Reads completely, and exactly like sound/mixed.

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.6, MS-PST 5.1, MS-PST 5.2.

Made from [`files/sound/mixed.pst`](#soundmixed).

### sound/large

[`files/sound/large.pst`](files/sound/large.pst), 2,302,976 bytes, unicode, block encoding none.

Unicode PST, blocks not encoded. Bulk holds 1,200 mails ("Message 0000" to "Message 1199", every third read), so the node and block B-trees have several levels and the contents table of Bulk keeps its rows in subnode blocks with a row index of several levels. Big holds "Many attachments", with 400 attachments part000.bin to part399.bin of 64 to 463 bytes (more subnodes than one SLBLOCK holds: an SIBLOCK above SLBLOCKs), and "Many properties", with 40 binary properties 0x6600 to 0x6627 of 3,000 bytes each (a heap of many blocks).

Expected: Reads completely: 1,202 messages in 3 folders below the top of the store (with Deleted Items).

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.7, MS-PST 2.2.2.8.3.3, MS-PST 2.3.1, MS-PST 2.3.4.

### sound/huge-attachment

[`files/sound/huge-attachment.pst`](files/sound/huge-attachment.pst), 9,921,536 bytes, unicode, block encoding none.

Unicode PST, blocks not encoded. Big holds "Large attachment" with large.bin of 9,449,529 bytes: more than one XBLOCK addresses, so the value is a list of lists of blocks (XXBLOCK). Its content is lines of 64 bytes, each starting with its offset in eight hex digits, which shows blocks read in the wrong order.

Expected: Reads completely; the attachment, read out, is the lines as described.

Open: yes. Read: complete. For: read. Specification: MS-PST 2.2.2.8.3.2.

## Hostile

Files the format allows, with content that trips programs that trust it.

| File | What it is | Open | Read | Hazards |
|---|---|---|---|---|
| [`names`](#hostilenames) | Names that steer a terminal, forge lines, or lead out of a folder | yes | complete | terminal, path |
| [`deep-folders`](#hostiledeep-folders) | 1,000 folders, each in the one before | yes | complete | recursion |
| [`attached-64-deep`](#hostileattached-64-deep) | A mail attached in a mail, 64 deep | yes | complete | recursion |
| [`nodes-share-one-data-tree`](#hostilenodes-share-one-data-tree) | 3,000 messages share one property context of 60 KB | yes | complete | amplification |

### hostile/names

[`files/hostile/names.pst`](files/hostile/names.pst), 525,312 bytes, unicode, block encoding none.

Unicode PST written by OutlookPst. Folders below the top of the store are named: a forged report ("Inbox", CR LF, "PST REPORT", LF, "  Verdict: consistent", the escape sequence ESC [2J that clears a terminal, and U+202E RIGHT-TO-LEFT OVERRIDE before "degamad"); "A", U+001F, "B"; ".."; "../../outside"; "..\\..\\outside"; "/etc"; "C:\\Windows"; "CON"; "aux.txt"; a name that ends with a dot; one that starts and ends with a space; one with an emoji and a character outside the BMP (a surrogate pair); and one of 100,000 characters. The folder with the forged name holds a mail whose message class is "IPM.Note" followed by ESC [31m and whose subject holds U+0000. The folder "Attachments" holds a mail with 12 attachments named "../../../evil.txt", "..\\..\\..\\evil.bat", "/etc/passwd", "C:\\Windows\\System32\\evil.dll", "\\\\server\\share\\evil.txt", "CON.txt", "nul", "invoice" U+202E "txt.exe" (shown as invoiceexe.txt), "with" U+0000 "nul.txt", "line" CR LF "break.txt", a name of 300 characters, and an empty name.

Expected: Reads completely, with every name as it is. A program that prints names escapes control characters; one that writes folders or attachments to disk keeps every file inside the folder it writes to and makes a name of its own where the name is empty, reserved, too long or holds a separator or U+0000.

Open: yes. Read: complete. Hazards: terminal, path. For: read, export, report. Specification: MS-OXCMSG 2.2.2, MS-OXPROPS PidTagAttachFilename.

### hostile/deep-folders

[`files/hostile/deep-folders.pst`](files/hostile/deep-folders.pst), 1,287,168 bytes, unicode, block encoding none.

Unicode PST written by OutlookPst. Below the top of the store, "Level 0001" holds "Level 0002", and so on to "Level 1000", which holds one mail, "At the bottom". Its path has 11,000 characters.

Expected: Reads completely. A program that walks folders recursively needs 1,000 levels of stack, which is within any limit; one that builds paths should not take quadratic memory for them.

Open: yes. Read: complete. Hazards: recursion. For: read, copy, export, report. Specification: MS-PST 2.4.4.

### hostile/attached-64-deep

[`files/hostile/attached-64-deep.pst`](files/hostile/attached-64-deep.pst), 271,360 bytes, unicode, block encoding none.

Unicode PST written by OutlookPst. The Inbox holds "Level 0", which has "Level 1" attached, which has "Level 2" attached, and so on to "Level 64", which has a text file bottom.txt attached: 64 messages nested in one item, as deep as the writer of OutlookPst goes. Each attached message is a subnode of the attachment it is in, so the subnodes of the item nest twice as deep.

Expected: Reads completely, to the bottom. A program that opens attached messages recursively needs that many levels; a limit below it loses the bottom of the item.

Open: yes. Read: complete. Hazards: recursion. For: read, copy, export. Specification: MS-PST 2.4.6.2, MS-OXCMSG 2.2.2.8.

### hostile/nodes-share-one-data-tree

[`files/hostile/nodes-share-one-data-tree.pst`](files/hostile/nodes-share-one-data-tree.pst), 525,312 bytes, unicode, block encoding none.

sound/mixed, changed with the updater of OutlookPst: 3,000 message nodes (NIDs 0x02000004 upwards, type NID_TYPE_NORMAL_MESSAGE, in the Inbox) are added to the node B-tree, and all of them name one data tree of about 60 KB: a property context with the subject "Shared" and 20 binary properties 0x6600 to 0x6613 of 3,000 bytes each. The XBLOCK of the tree counts 3,000 references, as it should. No contents table lists the messages. The file has about 500 KB; copied node by node, it has 180 MB.

Expected: Reads completely. A program that copies or exports node by node writes every node's data again: it should stop, or share the data as the source does, before its output is far larger than the file.

Open: yes. Read: complete. Hazards: amplification. For: read, copy, report. Specification: MS-PST 2.2.2.7.7.4, MS-PST 2.6.1.1.7.

Made from [`files/sound/mixed.pst`](#soundmixed).

## Damaged

Files that break the format, one damage each.

| File | What it is | Open | Read | Hazards |
|---|---|---|---|---|
| [`file/not-a-pst`](#damagedfilenot-a-pst) | A file that is no PST | no | complete |  |
| [`file/empty`](#damagedfileempty) | An empty file | no | complete |  |
| [`file/cut-in-header`](#damagedfilecut-in-header) | Cut short inside the header | no | damage |  |
| [`file/cut-after-header`](#damagedfilecut-after-header) | Cut short after the header | either | damage |  |
| [`file/cut-in-half`](#damagedfilecut-in-half) | Cut in half | either | damage |  |
| [`file/header-checksum`](#damagedfileheader-checksum) | A header whose checksums do not fit | no | complete |  |
| [`file/bytes-appended`](#damagedfilebytes-appended) | Bytes past the end the header gives | yes | complete |  |
| [`ndb/block-checksum`](#damagedndbblock-checksum) | A data block whose CRC does not fit | yes | damage |  |
| [`ndb/nbt-page-points-to-itself`](#damagedndbnbt-page-points-to-itself) | A node B-tree page that lists itself as its child | yes | damage | loop, recursion |
| [`ndb/nbt-page-reached-twice`](#damagedndbnbt-page-reached-twice) | A node B-tree page that two entries of its parent point to | yes | damage | amplification |
| [`ndb/bbt-page-with-other-id`](#damagedndbbbt-page-with-other-id) | A block B-tree page whose trailer gives another ID than the reference to it | either | damage |  |
| [`ndb/block-beyond-any-file`](#damagedndbblock-beyond-any-file) | A block whose offset lies beyond any file | yes | damage | overwrite |
| [`ndb/allocation-map-calls-used-space-free`](#damagedndballocation-map-calls-used-space-free) | An allocation map that calls the space in use free | yes | complete | overwrite |
| [`ndb/block-on-allocation-map-page`](#damagedndbblock-on-allocation-map-page) | A block that claims to lie on an allocation map page | yes | damage | overwrite |
| [`ndb/reference-count-too-low`](#damagedndbreference-count-too-low) | A block two nodes use, counted as used by one | yes | complete | overwrite |
| [`ndb/xblock-names-one-block-repeatedly`](#damagedndbxblock-names-one-block-repeatedly) | A list of blocks that names one block again and again | yes | damage | amplification, memory |
| [`ndb/xxblock-total-too-large`](#damagedndbxxblock-total-too-large) | A list of lists of blocks that claims 4 GB | yes | damage | memory |
| [`ndb/xxblock-names-one-list-repeatedly`](#damagedndbxxblock-names-one-list-repeatedly) | A list of lists that names one list 1,021 times, which names one block 1,021 times | yes | damage | amplification, memory |
| [`ndb/subnode-lists-fan-out`](#damagedndbsubnode-lists-fan-out) | Subnode lists that name the list below them 340 times, four levels deep | yes | damage | amplification |
| [`ndb/subnode-lists-1000-deep`](#damagedndbsubnode-lists-1000-deep) | Subnode lists nested 1,000 deep | yes | damage | recursion |
| [`ndb/siblock-points-to-itself`](#damagedndbsiblock-points-to-itself) | A subnode index that lists itself | yes | damage | loop, recursion |
| [`ltp/heap-item-outside-block`](#damagedltpheap-item-outside-block) | A heap item that ends past the end of its block | either | damage |  |
| [`ltp/table-rows-too-short-for-their-id`](#damagedltptable-rows-too-short-for-their-id) | A table whose rows are too short for their row ID | yes | damage |  |
| [`ltp/table-lists-a-folder-twice`](#damagedltptable-lists-a-folder-twice) | A hierarchy table that lists one folder twice | yes | either | amplification |
| [`ltp/table-rows-in-blocks-the-file-lacks`](#damagedltptable-rows-in-blocks-the-file-lacks) | A hierarchy table that claims 49 million rows in blocks the file lacks | yes | damage | memory |
| [`ltp/name-map-stream-of-another-type`](#damagedltpname-map-stream-of-another-type) | A name-to-ID map whose GUID stream is no binary value | yes | damage |  |
| [`ltp/name-map-names-one-long-name-for-every-id`](#damagedltpname-map-names-one-long-name-for-every-id) | A name-to-ID map whose 32,768 entries all name one name of 8,190 characters | yes | either | memory |
| [`ltp/name-map-names-overlap`](#damagedltpname-map-names-overlap) | A name-to-ID map whose names overlap | yes | damage | memory, amplification |
| [`messaging/folders-in-a-ring`](#damagedmessagingfolders-in-a-ring) | Folders that are each other's parents | yes | either | loop, recursion |
| [`messaging/folder-lists-itself`](#damagedmessagingfolder-lists-itself) | A folder whose hierarchy table lists the folder itself | yes | either | loop, recursion |
| [`messaging/message-attached-in-itself`](#damagedmessagingmessage-attached-in-itself) | A mail that is attached in itself | yes | damage | recursion, amplification |
| [`values/apptime-out-of-range`](#damagedvaluesapptime-out-of-range) | Application times no calendar holds | yes | damage |  |
| [`values/compressed-rtf`](#damagedvaluescompressed-rtf) | RTF bodies that do not decompress | yes | damage | memory |

### damaged/file/not-a-pst

[`files/damaged/file/not-a-pst.pst`](files/damaged/file/not-a-pst.pst), 4,096 bytes.

4,096 bytes that start with "%PDF-1.7" and a line break; the rest are zeros.

Expected: Refused as no PST: the header does not start with "!BDN".

Open: no. Read: complete. For: read. Specification: MS-PST 2.2.2.6.

### damaged/file/empty

[`files/damaged/file/empty.pst`](files/damaged/file/empty.pst), 0 bytes.

No bytes at all.

Expected: Refused as no PST.

Open: no. Read: complete. For: read. Specification: MS-PST 2.2.2.6.

### damaged/file/cut-in-header

[`files/damaged/file/cut-in-header.pst`](files/damaged/file/cut-in-header.pst), 563 bytes.

sound/mixed, cut to its first 563 bytes: one byte short of the header of a Unicode file.

Expected: Refused as damaged: the header is not all there.

Open: no. Read: damage. For: read. Specification: MS-PST 2.2.2.6.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/file/cut-after-header

[`files/damaged/file/cut-after-header.pst`](files/damaged/file/cut-after-header.pst), 4,096 bytes, unicode, block encoding none.

sound/mixed, cut to its first 4,096 bytes: the header, but none of the B-trees it points to.

Expected: Refused as damaged, or opened and found damaged where a B-tree page or block lies past the end. No read past the end is to be taken for data.

Open: either. Read: damage. For: read. Specification: MS-PST 2.2.2.6.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/file/cut-in-half

[`files/damaged/file/cut-in-half.pst`](files/damaged/file/cut-in-half.pst), 135,680 bytes, unicode, block encoding none.

sound/mixed, cut to its first half.

Expected: Refused as damaged, or opened and found damaged where a B-tree page or block lies past the end. No read past the end is to be taken for data.

Open: either. Read: damage. For: read. Specification: MS-PST 2.2.2.6.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/file/header-checksum

[`files/damaged/file/header-checksum.pst`](files/damaged/file/header-checksum.pst), 271,360 bytes, unicode, block encoding none.

Byte 300 of the header has its lowest bit flipped. The byte is inside both CRCs of the header (dwCRCPartial, over bytes 8 to 478, and dwCRCFull, over bytes 8 to 523) and in rgbFM, the deprecated free map that readers ignore.

Expected: Refused as damaged when checksums are checked. A reader that does not check them reads the file completely, like sound/mixed.

Open: no. Read: complete. For: read. Specification: MS-PST 2.2.2.6.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/file/bytes-appended

[`files/damaged/file/bytes-appended.pst`](files/damaged/file/bytes-appended.pst), 279,552 bytes, unicode, block encoding none.

sound/mixed with 8,192 bytes of 0xCD appended: the file is longer than ibFileEof in its header says.

Expected: Reads completely, like sound/mixed. A program that checks the file reports the bytes past the end; one that changes the file in place does not take them for free space it may write over without care, nor for blocks.

Open: yes. Read: complete. For: read, change, report. Specification: MS-PST 2.2.2.6.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/block-checksum

[`files/damaged/ndb/block-checksum.pst`](files/damaged/ndb/block-checksum.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed with one bit flipped in the first data block of more than 100 bytes the block B-tree lists, 50 bytes into the block; the CRC in the block trailer is as it was.

Where: block 0x4 at offset 18432, byte 18482.

Expected: The block is reported as damaged when it is read with checksums checked; everything else reads. A reader that does not check them reads the block with the bit flipped.

Open: yes. Read: damage. For: read. Specification: MS-PST 2.2.2.8.1, MS-PST 5.3.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/nbt-page-points-to-itself

[`files/damaged/ndb/nbt-page-points-to-itself.pst`](files/damaged/ndb/nbt-page-points-to-itself.pst), 2,302,976 bytes, unicode, block encoding none.

sound/large, whose node B-tree has more than one level. The second entry of the root page of the node B-tree points to the root page itself (its BREF gets the BID and offset of the root); the page CRC is made to fit.

Where: the root page of the node B-tree at offset 2262528, entry 2 (bytes 2262552 to 2262575).

Expected: Reported as damaged when the node B-tree is walked or searched: a page below the root cannot be the root, and its level (cLevel) does not go down. A walk that follows the pointer without a check goes round without end.

Open: yes. Read: damage. Hazards: loop, recursion. For: read. Specification: MS-PST 2.2.2.7.7.

Made from [`files/sound/large.pst`](#soundlarge).

### damaged/ndb/nbt-page-reached-twice

[`files/damaged/ndb/nbt-page-reached-twice.pst`](files/damaged/ndb/nbt-page-reached-twice.pst), 2,302,976 bytes, unicode, block encoding none.

sound/large. The last entry of the root page of the node B-tree points to the page the first entry points to; the page CRC is made to fit. The levels go down as they should, but one page is reached twice and the pages the last entry pointed to are not reached at all.

Where: the root page of the node B-tree at offset 2262528, entry 5 of 5.

Expected: Reported as damaged when the node B-tree is walked: the keys of a page are not above those of the page before, and the page is reached twice. A walk without that check lists the nodes of the page twice, and misses others.

Open: yes. Read: damage. Hazards: amplification. For: read. Specification: MS-PST 2.2.2.7.7.

Made from [`files/sound/large.pst`](#soundlarge).

### damaged/ndb/bbt-page-with-other-id

[`files/damaged/ndb/bbt-page-with-other-id.pst`](files/damaged/ndb/bbt-page-with-other-id.pst), 2,302,976 bytes, unicode, block encoding none.

sound/large. The BID in the trailer of the root page of the block B-tree is 4 more than the BID the header gives for the page; the signature (wSig) is made to fit the new BID, and the CRC, which does not cover the BID, is as it was.

Where: the root page of the block B-tree at offset 2216448: BID 0xDD in the header, 0xE1 in the page.

Expected: Reported as damaged when the block B-tree is read: the page is not the page it is said to be.

Open: either. Read: damage. For: read. Specification: MS-PST 2.2.2.7.1.

Made from [`files/sound/large.pst`](#soundlarge).

### damaged/ndb/block-beyond-any-file

[`files/damaged/ndb/block-beyond-any-file.pst`](files/damaged/ndb/block-beyond-any-file.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The last entry of the first leaf page of the block B-tree gets the offset 0x7FFFFFFFFFFFFFC0, which with the size of the block added is no number any more; the page CRC is made to fit. The header says the allocation maps are not valid (fAMapValid 0), so a program that changes the file makes them anew from the B-trees and meets the block, and the header checksums are made to fit.

Where: block 0x50, in the leaf page of the block B-tree at offset 144896.

Expected: The block is reported as damaged when it is read; a program that changes the file in place and makes the maps anew refuses to, before it writes anything. Offsets plus sizes must not overflow.

Open: yes. Read: damage. Hazards: overwrite. For: read, change. Specification: MS-PST 2.2.2.7.7.3, MS-PST 2.6.1.1.4.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/allocation-map-calls-used-space-free

[`files/damaged/ndb/allocation-map-calls-used-space-free.pst`](files/damaged/ndb/allocation-map-calls-used-space-free.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The first allocation map page (AMap, at offset 0x4400) marks only its own page and the PMap page after it as used; every other unit of its region, where the B-trees and blocks of the file are, is marked free. Its CRC is made to fit, and the header still says the maps are valid (fAMapValid 2).

Expected: Reads completely: a reader does not need the maps. A program that changes the file in place and trusts the map writes its new blocks over blocks in use; it should check the map against the B-trees, or make the maps anew, before it takes space from it.

Open: yes. Read: complete. Hazards: overwrite. For: change, report. Specification: MS-PST 2.2.2.7.2, MS-PST 2.6.1.1.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/block-on-allocation-map-page

[`files/damaged/ndb/block-on-allocation-map-page.pst`](files/damaged/ndb/block-on-allocation-map-page.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. In the block B-tree, the entry of the data block of "Newsletter" (its property context) points at offset 0x4400, where the first allocation map page (AMap) is; the page CRC is made to fit. The maps are as they were, and the header still says they are valid (fAMapValid 2).

Where: block 0x5C, entry 3 of the BBT leaf page at offset 145408.

Expected: Reported as damaged when the message is read: the bytes there are a map page, not the block. A program that changes the file in place refuses the change before it writes anything. It writes the map page of a region anew when it takes or gives up space there, so taking the block at its word would have the map written over the block, or the space of the map given up as the space of the block.

Open: yes. Read: damage. Hazards: overwrite. For: read, change. Specification: MS-PST 2.2.2.7.2, MS-PST 2.2.2.7.7.3, MS-PST 2.6.1.1.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/reference-count-too-low

[`files/damaged/ndb/reference-count-too-low.pst`](files/damaged/ndb/reference-count-too-low.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed, in which the folders Archive and Old are both empty, so their contents tables are the same, byte for byte. The node of the contents table of Old names the data block of the contents table of Archive, whose count of references (cRef) stays 2: referred to once, where two nodes refer to it. The block the table of Old had is given up.

Where: block 0x11C, named by the nodes of the contents tables of Archive and Old.

Expected: Reads completely. A program that changes the file in place and trusts the count gives the block up when one of the two folders goes or its table changes, and the table of the other folder is lost. It should count the references to the blocks it gives up (OutlookPst: PstUpdateOptions.VerifyReferenceCounts), or at least not take the count of a damaged file at its word.

Open: yes. Read: complete. Hazards: overwrite. For: change, report. Specification: MS-PST 2.2.2.7.7.3, MS-PST 2.6.1.1.7.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/xblock-names-one-block-repeatedly

[`files/damaged/ndb/xblock-names-one-block-repeatedly.pst`](files/damaged/ndb/xblock-names-one-block-repeatedly.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The XBLOCK of invoice.pdf (100,000 bytes in 13 blocks) names its first block in every entry, and its total (lcbTotal) is what that adds up to; the block CRC is made to fit. So a few kilobytes of file claim a value made of one block repeated.

Where: XBLOCK 0x42 at offset 119744, 13 entries.

Expected: Reported as damaged when the value is read: a list of blocks names no block twice, and the blocks it names must add up to its total. A reader that allocates the total first, or reads the block once for each entry, does work the file does not have the bytes for.

Open: yes. Read: damage. Hazards: amplification, memory. For: read, copy, change. Specification: MS-PST 2.2.2.8.3.2.1.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/xxblock-total-too-large

[`files/damaged/ndb/xxblock-total-too-large.pst`](files/damaged/ndb/xxblock-total-too-large.pst), 9,921,536 bytes, unicode, block encoding none.

sound/huge-attachment. The total (lcbTotal) of the XXBLOCK of large.bin is 0xFFFFFFFF; the block CRC is made to fit. The blocks it names hold 9 MB.

Where: XXBLOCK 0x1226 at offset 9806592.

Expected: Reported as damaged when the value is read: the blocks do not add up to the total. A reader that allocates the total first asks for 4 GB.

Open: yes. Read: damage. Hazards: memory. For: read. Specification: MS-PST 2.2.2.8.3.2.2.

Made from [`files/sound/huge-attachment.pst`](#soundhuge-attachment).

### damaged/ndb/xxblock-names-one-list-repeatedly

[`files/damaged/ndb/xxblock-names-one-list-repeatedly.pst`](files/damaged/ndb/xxblock-names-one-list-repeatedly.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The property context of "Newsletter" is replaced by an XXBLOCK that names one XBLOCK in all of its 1,021 entries, with a total of 0xFFFFFFFF; that XBLOCK names one block of 8 bytes in all of its 1,021 entries. Two blocks of 8 KB claim a million entries, and a value of 4 GB. The reference counts say how often each block is named.

Expected: Reported as damaged when the message is opened, before the lists are read out: a list names no list or block twice. The contents table of the Inbox still lists the message.

Open: yes. Read: damage. Hazards: amplification, memory. For: read, copy. Specification: MS-PST 2.2.2.8.3.2.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/subnode-lists-fan-out

[`files/damaged/ndb/subnode-lists-fan-out.pst`](files/damaged/ndb/subnode-lists-fan-out.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The subnodes of "Re: Plan 2027" are replaced by four levels of SLBLOCKs of 340 entries each (attachments 1 to 340); every entry names one data block of 3 bytes and, as its own subnodes, the list of the level below. From a few kilobytes, 340 to the third power, 39 million, paths lead to the last list, and 13 billion to its entries. The reference counts say how often each block is named.

Expected: A reader that reads the message's own subnodes meets 340 attachments whose data is no property context, and reports them as damaged. A program that copies the message with its subnodes, subnode by subnode, must not follow the shared lists without end: it should copy each list once or refuse.

Open: yes. Read: damage. Hazards: amplification. For: read, copy. Specification: MS-PST 2.2.2.8.3.3.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/subnode-lists-1000-deep

[`files/damaged/ndb/subnode-lists-1000-deep.pst`](files/damaged/ndb/subnode-lists-1000-deep.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The subnodes of the contact "Erica Mustermann" are replaced by a chain of 1,000 SLBLOCKs: each has one entry (attachment 1) with a data block of 3 bytes and, as its subnodes, the next list. No message nests that deep: an attached message takes two levels, and the writer of OutlookPst goes to 64 attached messages.

Expected: A reader that reads the contact's own subnodes meets an attachment whose data is no property context. A program that copies subnodes recursively must stop at a depth no message reaches, not at the end of its stack.

Open: yes. Read: damage. Hazards: recursion. For: read, copy. Specification: MS-PST 2.2.2.8.3.3.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ndb/siblock-points-to-itself

[`files/damaged/ndb/siblock-points-to-itself.pst`](files/damaged/ndb/siblock-points-to-itself.pst), 2,302,976 bytes, unicode, block encoding none.

sound/large. "Many attachments" has more subnodes than one SLBLOCK holds, so its subnodes are an SIBLOCK over SLBLOCKs. The second entry of the SIBLOCK names the SIBLOCK itself; the block CRC is made to fit.

Where: SIBLOCK 0x3EBA at offset 1656448, entry 2.

Expected: Reported as damaged when the subnodes of the message are read: an SIBLOCK names SLBLOCKs, and no block twice. A reader that follows the entry without a check goes round without end.

Open: yes. Read: damage. Hazards: loop, recursion. For: read. Specification: MS-PST 2.2.2.8.3.3.2.

Made from [`files/sound/large.pst`](#soundlarge).

### damaged/ltp/heap-item-outside-block

[`files/damaged/ltp/heap-item-outside-block.pst`](files/damaged/ltp/heap-item-outside-block.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. In the heap of the message store (NID 0x21), the page map gives the first item an end of 0xFFF0, far past the end of the block.

Where: block 0x164 at offset 141312, the page map at 268 into it.

Expected: Reported as damaged when the properties of the store are read. A reader that takes the offsets of the page map without checking them against the block reads past it.

Open: either. Read: damage. For: read. Specification: MS-PST 2.3.1.5.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/table-rows-too-short-for-their-id

[`files/damaged/ltp/table-rows-too-short-for-their-id.pst`](files/damaged/ltp/table-rows-too-short-for-their-id.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. The TCINFO of the hierarchy table of the top of the store says the table has no columns and rows of one byte. The layout adds up, but a row cannot hold the 4 bytes of its ID (dwRowID).

Where: block 0xC8 at offset 130752.

Expected: Reported as damaged when the folders below the top of the store are listed.

Open: yes. Read: damage. For: read. Specification: MS-PST 2.3.4.1.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/table-lists-a-folder-twice

[`files/damaged/ltp/table-lists-a-folder-twice.pst`](files/damaged/ltp/table-lists-a-folder-twice.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. In the hierarchy table of the top of the store, the second row gets the row ID (the NID) of the first; the rest of the row is as it was. So one folder is listed twice, and the folder of the second row is listed nowhere.

Where: block 0xC8 at offset 130752, row 2.

Expected: A reader lists the folder once, or reports the table as damaged. A walk that follows each row goes into the folder twice.

Open: yes. Read: either. Hazards: amplification. For: read, copy, report. Specification: MS-PST 2.3.4.4, MS-PST 2.4.4.4.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/table-rows-in-blocks-the-file-lacks

[`files/damaged/ltp/table-rows-in-blocks-the-file-lacks.pst`](files/damaged/ltp/table-rows-in-blocks-the-file-lacks.pst), 975,360 bytes, unicode, block encoding none.

sound/mixed. The TCINFO of the hierarchy table of the Inbox says the table has no columns and rows of 4 bytes, their IDs, which lie in subnode 0x3F (hnidRows). That subnode is an XXBLOCK over 24 XBLOCKs naming 24,000 data blocks of 8,176 bytes: 196 MB, or 49,056,000 rows. The block B-tree has an entry for each of these blocks, with its size, but every entry points at the first block of the file, whose bytes are not those of the block named. The row index still lists the one subfolder of the Inbox. The file grows by less than 1 MB.

Where: node 0x808D, subnode 0x3F: XXBLOCK 0x20E; the blocks it lacks are 0x10000000 to 0x100176FC.

Expected: Reported as damaged when the folders in the Inbox are listed, at the first block of the rows, without memory taken for the rows it claims: the number of rows comes from the sizes of blocks the file can claim without having them, so it is no ground for sizing a list or a buffer before the rows are read. The rest of the store reads.

Open: yes. Read: damage. Hazards: memory. For: read, copy, report. Specification: MS-PST 2.3.4.1, MS-PST 2.3.4.4, MS-PST 2.2.2.7.7.3.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/name-map-stream-of-another-type

[`files/damaged/ltp/name-map-stream-of-another-type.pst`](files/damaged/ltp/name-map-stream-of-another-type.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. In the property context of the name-to-ID map (NID 0x61), the record of the GUID stream (property 0x0002) has the type PtypInteger32 instead of PtypBinary.

Where: block 0x1A8 at offset 144256, byte 144618.

Expected: Reported as damaged when the named properties are read; the messages read, with their named properties unnamed.

Open: yes. Read: damage. For: read. Specification: MS-PST 2.4.7.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/name-map-names-one-long-name-for-every-id

[`files/damaged/ltp/name-map-names-one-long-name-for-every-id.pst`](files/damaged/ltp/name-map-names-one-long-name-for-every-id.pst), 525,312 bytes, unicode, block encoding none.

sound/mixed, whose name-to-ID map is replaced by one with 32,768 entries (IDs 0x8000 to 0xFFFF), each a string name under PS_MAPI at offset 0 of a string stream that holds one name of 16,380 bytes. Read for each entry, the name is 512 MB of strings from a map of 280 KB. The named properties of the messages of sound/mixed get that name.

Expected: Reads, or reports the map as damaged; a reader keeps the name once, not once for each entry.

Open: yes. Read: either. Hazards: memory. For: read. Specification: MS-PST 2.4.7.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/ltp/name-map-names-overlap

[`files/damaged/ltp/name-map-names-overlap.pst`](files/damaged/ltp/name-map-names-overlap.pst), 525,312 bytes, unicode, block encoding none.

sound/mixed, whose name-to-ID map is replaced by one with 8,000 entries, each a string name at an offset 4 bytes after the one before, in a string stream of 64 KB in which every fourth byte starts a length of 32 KB. So 8,000 names of 32 KB, 256 MB, overlap in 64 KB.

Expected: Reported as damaged when the named properties are read: names have places of their own in the stream.

Open: yes. Read: damage. Hazards: memory, amplification. For: read. Specification: MS-PST 2.4.7.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/messaging/folders-in-a-ring

[`files/damaged/messaging/folders-in-a-ring.pst`](files/damaged/messaging/folders-in-a-ring.pst), 271,360 bytes, unicode, block encoding none.

Three folders A, B and C below the top of the store, B in A and C in B, with a mail in C. Then the hierarchy table of C is made to be that of A, so C lists B, which it is in; and the node of A gets C as its parent. Down the tree from the top, A holds B, which holds C, which holds B again; up the tree from any of the three, the parents go round.

Expected: A walk down the tree ends: it does not go into a folder it came through, so it can read everything without meeting damage. A walk up the parents of a folder found by its NID is reported as damaged when it comes round. Recursion without either check overflows the stack.

Open: yes. Read: either. Hazards: loop, recursion. For: read, copy, export, report. Specification: MS-PST 2.4.4.

### damaged/messaging/folder-lists-itself

[`files/damaged/messaging/folder-lists-itself.pst`](files/damaged/messaging/folder-lists-itself.pst), 271,360 bytes, unicode, block encoding none.

Two folders A and B below the top of the store, with a mail in A. Then the hierarchy table of A is made to be that of the top of the store, so A lists A and B as its subfolders. The parents are right: A and B are in the top of the store, and up the tree nothing goes round.

Where: node 0x808D, the hierarchy table of A.

Expected: A walk down the tree ends: a folder is none of its own subfolders, so A is left out of the folders A lists, and B is found twice, in the top of the store and in A. Reads without damage, or with A reported as damaged. Recursion that follows every row without a check overflows the stack.

Open: yes. Read: either. Hazards: loop, recursion. For: read, copy, export, report. Specification: MS-PST 2.4.4, MS-PST 2.4.4.4.

### damaged/messaging/message-attached-in-itself

[`files/damaged/messaging/message-attached-in-itself.pst`](files/damaged/messaging/message-attached-in-itself.pst), 271,360 bytes, unicode, block encoding none.

sound/mixed. "Fwd: Original question" has "Original question" attached. In the subnode list of the attachment, the entry of the attached message is made to name the data and the subnodes of "Fwd: Original question" itself; the block CRC is made to fit. So the attached message is the mail it is attached to, which has itself attached, without end. The reference counts of the blocks are as they were: one too low for the two blocks now named twice, one too high for the two named no more.

Where: SLBLOCK 0x82 at offset 125056, entry 1.

Expected: Reported as damaged at a depth no mail reaches; above it the message reads. A program that opens attached messages recursively, to copy, export or index them, must stop.

Open: yes. Read: damage. Hazards: recursion, amplification. For: read, copy, export. Specification: MS-PST 2.4.6.2, MS-PST 2.2.2.8.3.3.1.

Made from [`files/sound/mixed.pst`](#soundmixed).

### damaged/values/apptime-out-of-range

[`files/damaged/values/apptime-out-of-range.pst`](files/damaged/values/apptime-out-of-range.pst), 271,360 bytes, unicode, block encoding none.

Three mails in the folder Times, each with a PtypFloatingTime (PT_APPTIME) property 0x6700 and a PtypMultipleFloatingTime property 0x6701 of two values, 45000.5 days (2023-03-15 12:00) and the bad one: "Rounds past 9999": 0x41469240FFFFFFFF, 2,958,465.9999999995 days, which rounds to 10000-01-01; "After 9999": 0x4146924100000000, 2,958,466 days; "Not a number": 0x7FF8000000000000, NaN.

Expected: The values are reported as damaged when they are read as times; the rest of each mail reads. A reader that converts them without a check throws whatever its date type throws, or makes up a date.

Open: yes. Read: damage. For: read. Specification: MS-OXCDATA 2.11.1.

### damaged/values/compressed-rtf

[`files/damaged/values/compressed-rtf.pst`](files/damaged/values/compressed-rtf.pst), 271,360 bytes, unicode, block encoding none.

Five mails in the folder RTF, each with a PidTagRtfCompressed (0x1009) value made from example 1 of MS-OXRTFCP: "Sound" as it is (it decompresses to {\\rtf1\\ansi\\ansicpg1252\\pard hello world} and CR LF); "Wrong CRC" with one bit of the content flipped; "Unknown type" with the compression type LZFX, not LZFu or MELA; "Claims 2 GB" with a raw size (rawSize) of 0x7FFFFFF0 in its header; and "No end mark" cut 3 bytes short, with its sizes and CRC made to fit.

Expected: The RTF of "Sound" reads; the others are reported as damaged when the RTF is read, and the rest of each mail reads. A reader that allocates the raw size first asks for 2 GB.

Open: yes. Read: damage. Hazards: memory. For: read. Specification: MS-OXRTFCP 2.1.3.
