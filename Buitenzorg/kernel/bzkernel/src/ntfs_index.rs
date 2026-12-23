//! Changes to a folder's index ($I30) as the B-tree it is (since 2026-12-23).
//!
//! A node is a sorted list of entries: the folder's $INDEX_ROOT, in its MFT
//! record, or an INDX block of $INDEX_ALLOCATION. In a node that is not a leaf
//! every entry points to the node with the names before it, and the last, which
//! has no name, to the one with the names after all of them. All leaves are
//! equally deep.
//!
//! The nodes an operation needs are read into memory, changed there, and
//! written at the end (`commit`):
//!
//! - A block with too many entries is split: the first half moves to a new
//!   block, the entry between the halves up into the parent. A root that no
//!   longer fits its record moves to a block, and the tree is a level deeper.
//! - An entry leaves an inner node by changing places with the one before it in
//!   order, which is in a leaf. A leaf left without entries goes, and the entry
//!   that led to it moves into the leaf next to it; the parent may then be
//!   without entries in turn, up to the root.
//!
//! There is no journal here ($LogFile is not written), so the order of the
//! writes has to do: entries arrive in their new place before they leave the
//! old one. If the power fails in between, a name is there twice, or a block is
//! marked used that is not; no name is missing, and chkdsk puts it right.

use alloc::collections::BTreeSet;

use super::*;

const LOOP: &str = "NTFS: the folder's index loops";
const SHAPE: &str = "NTFS: the folder's index has a shape that is not changed (let Windows check the disk)";
/// Bytes in front of the entries of a new block: its header and the update
/// sequence array.
const HEAD: usize = 64;

/// An entry as it is in memory: its bytes without the pointer, and the node it
/// points to.
struct Item {
    bytes: Vec<u8>,
    child: Option<usize>,
}

impl Item {
    /// The last entry of a node.
    fn end(child: Option<usize>) -> Item {
        let mut bytes = vec![0u8; 16];
        put16(&mut bytes, 12, 2);
        Item { bytes, child }
    }
    fn is_end(&self) -> bool {
        le16(&self.bytes, 12) & 2 != 0
    }
    fn name(&self) -> Vec<u16> {
        key_name(&self.bytes[16..])
    }
    fn space(&self) -> u8 {
        self.bytes.get(16 + 65).copied().unwrap_or(0)
    }
    fn record(&self) -> u64 {
        le64(&self.bytes, 0) & 0xFFFF_FFFF_FFFF
    }
    fn len(&self) -> usize {
        self.bytes.len() + if self.child.is_some() { 8 } else { 0 }
    }
}

/// A node in memory; number 0 is the root.
#[derive(Default)]
struct Page {
    /// Byte of $INDEX_ALLOCATION, for a block that has one.
    place: Option<u64>,
    /// None = not read yet.
    items: Option<Vec<Item>>,
    parent: usize,
    /// Most bytes of entries.
    room: usize,
    /// Different from what is on the disk; `gained` if entries came to it.
    changed: bool,
    gained: bool,
    /// Not on the disk before.
    fresh: bool,
    /// No longer part of the tree.
    gone: bool,
}

/// A folder's index, read as far as needed.
pub(super) struct Index<'a> {
    fs: &'a Ntfs,
    folder: Folder,
    up: &'a [u16],
    pages: Vec<Page>,
}

impl<'a> Index<'a> {
    pub(super) fn open(fs: &'a Ntfs, dev: &mut dyn BlockDevice, folder: u64, up: &'a [u16]) -> Result<Self, &'static str> {
        let folder = fs.folder(dev, folder)?;
        if !(1024..=65536).contains(&folder.block) || !folder.block.is_power_of_two() {
            return Err("NTFS: an index block size that cannot be");
        }
        Ok(Index { fs, folder, up, pages: vec![Page::default()] })
    }

    fn load(&mut self, dev: &mut dyn BlockDevice, p: usize) -> Result<(), &'static str> {
        if self.pages[p].items.is_some() {
            return Ok(());
        }
        let node = match self.pages[p].place {
            None => Ntfs::root_node(&self.folder),
            Some(off) => {
                let node = self.fs.read_block(dev, &self.folder, off)?[24..].to_vec();
                self.pages[p].room = (le32(&node, 8) as usize).min(node.len()).saturating_sub(le32(&node, 0) as usize);
                node
            }
        };
        let mut items = Vec::new();
        for e in node_ents(&node)? {
            let mut len = e.len;
            let mut child = None;
            if e.flags & 1 != 0 {
                len = len.checked_sub(8).filter(|l| *l >= 16).ok_or("NTFS: bad index entry")?;
                let place = Some(self.fs.block_at(&self.folder, le64(&node, e.pos + len)));
                if self.pages.len() > 100_000 || self.pages.iter().any(|q| q.place == place) {
                    return Err(LOOP);
                }
                child = Some(self.pages.len());
                self.pages.push(Page { place, parent: p, ..Page::default() });
            }
            items.push(Item { bytes: node[e.pos..e.pos + len].to_vec(), child });
        }
        self.pages[p].items = Some(items);
        Ok(())
    }

    fn items(&mut self, p: usize) -> &mut Vec<Item> {
        self.pages[p].items.as_mut().expect("a node that was read")
    }

    fn touch(&mut self, p: usize, gained: bool) {
        self.pages[p].changed = true;
        self.pages[p].gained |= gained;
    }

    /// Where `name` is (node, entry, true), or the place in a leaf where it
    /// would go.
    fn search(&mut self, dev: &mut dyn BlockDevice, name: &[u16]) -> Result<(usize, usize, bool), &'static str> {
        let mut p = 0;
        for _ in 0..32 {
            self.load(dev, p)?;
            let up = self.up;
            let mut slot = 0;
            for item in self.items(p).iter().take_while(|i| !i.is_end()) {
                let other = item.name();
                if same_upper(up, &other, name) {
                    return Ok((p, slot, true));
                }
                if collate(up, &other, name) != Ordering::Less {
                    break;
                }
                slot += 1;
            }
            match self.items(p)[slot].child {
                Some(child) => p = child,
                None => return Ok((p, slot, false)),
            }
        }
        Err("NTFS: the folder's index is too deep")
    }

    /// The entry of record `n` with this name.
    fn find(&mut self, dev: &mut dyn BlockDevice, n: u64, name: &[u16], space: u8) -> Result<Option<(usize, usize)>, &'static str> {
        let wanted = |i: &Item| !i.is_end() && i.record() == n && i.space() == space && i.name() == name;
        let (p, slot, found) = self.search(dev, name)?;
        if found && wanted(&self.items(p)[slot]) {
            return Ok(Some((p, slot)));
        }
        // names that differ by case alone, or an order that is not ours
        let mut p = 0;
        while p < self.pages.len() {
            if !self.pages[p].gone {
                self.load(dev, p)?;
                if let Some(slot) = self.items(p).iter().position(wanted) {
                    return Ok(Some((p, slot)));
                }
            }
            p += 1;
        }
        Ok(None)
    }

    pub(super) fn insert(&mut self, dev: &mut dyn BlockDevice, name: &[u16], entry: &[u8]) -> Result<(), &'static str> {
        let (p, slot, found) = self.search(dev, name)?;
        if found {
            return Err("a file or folder with that name already exists");
        }
        self.items(p).insert(slot, Item { bytes: entry.to_vec(), child: None });
        self.touch(p, true);
        self.split(p)
    }

    /// Removes the entry of record `n` with this name; whether there was one.
    pub(super) fn remove(&mut self, dev: &mut dyn BlockDevice, n: u64, name: &[u16], space: u8) -> Result<bool, &'static str> {
        let Some((p, slot)) = self.find(dev, n, name, space)? else { return Ok(false) };
        let Some(child) = self.items(p)[slot].child else {
            self.items(p).remove(slot);
            self.touch(p, false);
            self.merge(dev, p)?;
            return Ok(true);
        };
        // the last entry of the subtree before it takes its place
        let mut q = child;
        for _ in 0..32 {
            self.load(dev, q)?;
            match self.items(q).last().and_then(|i| i.child) {
                Some(c) => q = c,
                None => break,
            }
        }
        let count = self.items(q).len();
        if count < 2 || self.items(q)[count - 1].child.is_some() {
            return Err(SHAPE);
        }
        let last = self.items(q).remove(count - 2);
        self.items(p)[slot].bytes = last.bytes;
        self.touch(p, true);
        self.touch(q, false);
        self.split(p)?;
        self.merge(dev, q)?;
        Ok(true)
    }

    /// Splits node `p`, and those above it, until each fits a block. (Whether
    /// the root fits its record shows when that is put together.)
    fn split(&mut self, mut p: usize) -> Result<(), &'static str> {
        while p != 0 {
            let room = self.pages[p].room;
            let items = self.items(p);
            let all: usize = items.iter().map(Item::len).sum();
            if all <= room {
                return Ok(());
            }
            if items.len() < 4 {
                return Err(SHAPE);
            }
            // the entry in the middle, with at least one on either side
            let mut before = 0;
            let middle = items.iter().position(|i| {
                before += i.len();
                before > all / 2
            });
            let middle = middle.unwrap_or(1).clamp(1, items.len() - 3);
            let mut first: Vec<Item> = items.drain(..=middle).collect();
            let up = first.pop().expect("at least two");
            first.push(Item::end(up.child));
            let parent = self.pages[p].parent;
            let new = self.add(first, parent);
            let slot = self.items(parent).iter().position(|i| i.child == Some(p)).ok_or(SHAPE)?;
            self.items(parent).insert(slot, Item { bytes: up.bytes, child: Some(new) });
            self.touch(parent, true);
            self.touch(p, false);
            p = parent;
        }
        Ok(())
    }

    /// A new block with these entries.
    fn add(&mut self, items: Vec<Item>, parent: usize) -> usize {
        let new = self.pages.len();
        for child in items.iter().filter_map(|i| i.child) {
            self.pages[child].parent = new;
        }
        self.pages.push(Page { items: Some(items), parent, room: self.folder.block as usize - HEAD, changed: true, gained: true, fresh: true, ..Page::default() });
        new
    }

    /// The root's entries move to a block, and the root only points there.
    fn deepen(&mut self) -> Result<(), &'static str> {
        let items = core::mem::take(self.items(0));
        let new = self.add(items, 0);
        *self.items(0) = vec![Item::end(Some(new))];
        self.touch(0, true);
        self.split(new)
    }

    /// Takes node `p` out of the tree if it has no entries left, and so on up.
    fn merge(&mut self, dev: &mut dyn BlockDevice, mut p: usize) -> Result<(), &'static str> {
        while p != 0 && self.items(p).len() == 1 {
            // what an inner node still has: one node below
            let rest = self.items(p)[0].child;
            let above = self.pages[p].parent;
            let slot = self.items(above).iter().position(|i| i.child == Some(p)).ok_or(SHAPE)?;
            let last = self.items(above).len() - 1;
            self.pages[p].gone = true;
            if last == 0 {
                // only the root may be without entries; the tree loses a level
                if above != 0 {
                    return Err(SHAPE);
                }
                self.items(0)[0].child = rest;
                if let Some(c) = rest {
                    self.pages[c].parent = 0;
                }
                self.touch(0, true);
                return Ok(());
            }
            // The entry that divided it from its neighbour goes there, with
            // what was below it.
            let (moved, next, at_front) = if slot < last {
                let e = self.items(above).remove(slot);
                (e.bytes, self.items(above)[slot].child, true)
            } else {
                let e = self.items(above).remove(slot - 1);
                self.items(above)[slot - 1].child = e.child;
                (e.bytes, e.child, false)
            };
            let next = next.ok_or(SHAPE)?;
            self.load(dev, next)?;
            let items = self.items(next);
            if items[0].child.is_some() != rest.is_some() {
                return Err(SHAPE);
            }
            if at_front {
                items.insert(0, Item { bytes: moved, child: rest });
            } else {
                let end = items.len() - 1;
                let child = core::mem::replace(&mut items[end].child, rest);
                items.insert(end, Item { bytes: moved, child });
            }
            if let Some(c) = rest {
                self.pages[c].parent = next;
            }
            self.touch(next, true);
            self.touch(above, false);
            self.split(next)?;
            p = above;
        }
        Ok(())
    }

    /// The entries of a node as they are on the disk.
    fn bytes(&self, p: usize) -> Vec<u8> {
        let mut out = Vec::new();
        for i in self.pages[p].items.as_deref().unwrap_or(&[]) {
            let at = out.len();
            out.extend_from_slice(&i.bytes);
            if let Some(c) = i.child {
                out.extend_from_slice(&self.number(self.pages[c].place.unwrap_or(0)).to_le_bytes());
            }
            put16(&mut out, at + 8, i.len() as u16);
            put16(&mut out, at + 12, le16(&i.bytes, 12) & !1 | i.child.is_some() as u16);
        }
        out
    }

    /// The number a block goes by: in clusters, or in sectors if clusters are
    /// larger than blocks.
    fn number(&self, place: u64) -> u64 {
        place / if self.folder.block >= self.fs.cluster { self.fs.cluster } else { 512 }
    }

    /// The folder's record with the root as it is now, and with these runs and
    /// this bitmap for the blocks, if it has any.
    fn record(&self, runs: &[(u64, u64)], size: u64, bitmap: Option<&[u8]>) -> Result<Vec<u8>, &'static str> {
        let rs = self.fs.record_size as usize;
        let f = &self.folder;
        let entries = self.bytes(0);
        let (voff, _) = value(&f.rec, f.root);
        let mut v = f.rec[voff..voff + 16].to_vec();
        let total = 16 + entries.len() as u32;
        for n in [16, total, total, self.pages[0].items.as_ref().is_some_and(|i| i[0].child.is_some()) as u32] {
            v.extend_from_slice(&n.to_le_bytes());
        }
        v.extend_from_slice(&entries);
        let mut a = res_attr(ATTR_INDEX_ROOT, &I30, &v, false);
        a[12..14].copy_from_slice(&f.rec[f.root + 12..f.root + 14]);
        let mut rec = splice(&f.rec, f.root, le32(&f.rec, f.root + 4) as usize, &a, rs)?;
        if runs.is_empty() {
            return Ok(rec);
        }
        for a in [Some(nonres_attr(ATTR_INDEX_ALLOCATION, &I30, runs, self.fs.cluster, size)), bitmap.map(|b| res_attr(ATTR_BITMAP, &I30, b, false))].into_iter().flatten() {
            rec = match all_attrs(&rec, le32(&a, 0)).into_iter().find(|&(p, _)| rec[p + 9] == 4) {
                Some((p, len)) => splice(&rec, p, len, &a, rs)?,
                None => add_attr(&rec, &a, rs)?,
            };
        }
        Ok(rec)
    }

    /// Writes what changed.
    pub(super) fn commit(mut self, dev: &mut dyn BlockDevice) -> Result<(), &'static str> {
        let mut added = Vec::new();
        let r = self.commit_with(dev, &mut added);
        if r.is_err() {
            self.fs.free_clusters(dev, &added)?;
        }
        r
    }

    fn commit_with(&mut self, dev: &mut dyn BlockDevice, added: &mut Vec<(u64, u64)>) -> Result<(), &'static str> {
        let (fs, block) = (self.fs, self.folder.block);
        // the blocks there are, and which of them are in use
        let mut runs: Vec<(u64, u64)> = Vec::new();
        let mut size = 0;
        if let Some(a) = &self.folder.alloc {
            for r in &a.runs {
                runs.push((r.1.ok_or("NTFS: an index with holes")?, r.2));
            }
            size = a.size;
        }
        let map = fs.attributes(dev, self.folder.n)?.into_iter().find(|a| a.kind == ATTR_BITMAP && a.name == "$I30");
        let (mut used, outside) = match map {
            None => (Vec::new(), None),
            Some(a) => match a.resident {
                Some(b) => (b, None),
                None => (fs.read_runs(dev, &a.runs, 0, a.size)?, Some(a.runs)),
            },
        };
        // The root has to fit its record, next to where the blocks are, which
        // is known once every new block has a place.
        let mut deeper = false;
        let mut taken = 0;
        let rec = loop {
            for p in 1..self.pages.len() {
                if self.pages[p].gone || self.pages[p].place.is_some() {
                    continue;
                }
                let free = (0..).find(|&i: &usize| used.get(i / 8).is_none_or(|b| b & 1 << (i % 8) == 0)).expect("there is always a next one");
                if free / 8 >= used.len() {
                    if outside.is_some() {
                        return Err("NTFS: the folder is too large to add to");
                    }
                    used.resize((free / 8 + 1).next_multiple_of(8), 0);
                }
                used[free / 8] |= 1 << (free % 8);
                self.pages[p].place = Some(free as u64 * block);
                size = size.max((free as u64 + 1) * block);
            }
            let have: u64 = runs.iter().map(|r| r.1).sum();
            let need = size.div_ceil(fs.cluster).saturating_sub(have);
            if need > 0 {
                // a few at once, so that a growing folder stays in few pieces
                let more = fs.alloc_clusters(dev, need.max((have / 4).min(16))).or_else(|_| fs.alloc_clusters(dev, need))?;
                for &(at, n) in &more {
                    added.push((at, n));
                    match runs.last_mut() {
                        Some(last) if last.0 + last.1 == at => last.1 += n,
                        _ => runs.push((at, n)),
                    }
                }
                taken += 1;
            }
            match self.record(&runs, size, outside.is_none().then_some(&used)) {
                Ok(rec) => break rec,
                Err(_) if !deeper && self.items(0).len() > 1 => {
                    deeper = true;
                    self.deepen()?;
                }
                Err(_) => return Err("NTFS: the folder's record is full"),
            }
        };
        let grown = taken > 0 || size != self.folder.alloc.as_ref().map_or(0, |a| a.size);
        let places = absolute(&runs);

        // 1: new blocks, which nothing points to yet
        let live: Vec<usize> = (1..self.pages.len()).filter(|&p| self.pages[p].changed && !self.pages[p].gone).collect();
        let new: Vec<usize> = live.iter().copied().filter(|&p| self.pages[p].fresh).collect();
        for &p in &new {
            self.write_block(dev, &places, p)?;
        }
        // 2: what entries came to, from the root down
        let put_record = |me: &mut Self, dev: &mut dyn BlockDevice, rec: Vec<u8>, used: &[u8]| -> Result<(), &'static str> {
            if let Some(at) = &outside {
                fs.write_runs(dev, at, 0, used)?;
            }
            fs.write_record(dev, me.folder.n, &rec)?;
            me.folder.rec = rec;
            Ok(())
        };
        let mut written = false;
        if !new.is_empty() || grown || self.pages[0].gained {
            put_record(self, dev, rec.clone(), &used)?;
            written = true;
        }
        let mut old: Vec<(bool, usize, usize)> =
            live.iter().filter(|p| !new.contains(p)).map(|&p| (!self.pages[p].gained, self.depth(p), p)).collect();
        old.sort_unstable();
        // 3: then what entries only left
        for (_, _, p) in old {
            self.write_block(dev, &places, p)?;
        }
        // 4: blocks that are no longer needed
        let gone: Vec<u64> = self.pages.iter().filter(|p| p.gone && !p.fresh).filter_map(|p| p.place).collect();
        if !gone.is_empty() || self.pages[0].changed && !written {
            for at in gone {
                let i = (at / block) as usize;
                if let Some(b) = used.get_mut(i / 8) {
                    *b &= !(1 << (i % 8));
                }
            }
            self.folder.root = all_attrs(&self.folder.rec, ATTR_INDEX_ROOT).into_iter().find(|&(p, _)| self.folder.rec[p + 9] == 4).map(|p| p.0).ok_or(SHAPE)?;
            let rec = self.record(&runs, size, outside.is_none().then_some(&used))?;
            put_record(self, dev, rec, &used)?;
        }
        Ok(())
    }

    fn depth(&self, mut p: usize) -> usize {
        let mut d = 0;
        while p != 0 && d < 64 {
            p = self.pages[p].parent;
            d += 1;
        }
        d
    }

    fn write_block(&self, dev: &mut dyn BlockDevice, places: &[(u64, Option<u64>, u64)], p: usize) -> Result<(), &'static str> {
        let page = &self.pages[p];
        let place = page.place.ok_or(SHAPE)?;
        let entries = self.bytes(p);
        let mut b = if page.fresh {
            let mut b = vec![0u8; self.folder.block as usize];
            b[..4].copy_from_slice(b"INDX");
            put16(&mut b, 4, 40);
            let sectors = b.len() / 512;
            put16(&mut b, 6, sectors as u16 + 1);
            put64(&mut b, 16, self.number(place));
            put32(&mut b, 24, HEAD as u32 - 24);
            let room = b.len() as u32 - 24;
            put32(&mut b, 32, room);
            b
        } else {
            self.fs.read_block(dev, &self.folder, place)?
        };
        let first = 24 + le32(&b, 24) as usize;
        if first + entries.len() > b.len() || entries.len() > page.room {
            return Err(SHAPE);
        }
        b[first..first + entries.len()].copy_from_slice(&entries);
        b[first + entries.len()..].fill(0);
        put32(&mut b, 28, (first - 24 + entries.len()) as u32);
        b[36] = page.items.as_ref().is_some_and(|i| i[0].child.is_some()) as u8;
        unfixup(&mut b);
        self.fs.write_runs(dev, places, place, &b)
    }

    /// Reads all of the index and checks it as chkdsk would: names in order,
    /// leaves equally deep, no empty block, the bitmap right. Returns (names,
    /// blocks, levels).
    pub(super) fn verify(&mut self, dev: &mut dyn BlockDevice) -> Result<(usize, usize, usize), &'static str> {
        let mut p = 0;
        while p < self.pages.len() {
            self.load(dev, p)?;
            p += 1;
        }
        let mut names: Vec<Vec<u16>> = Vec::new();
        let mut leaves = BTreeSet::new();
        // in order, without recursion: (node, entry)
        let mut stack = vec![(0usize, 0usize)];
        while let Some((p, slot)) = stack.pop() {
            let depth = self.depth(p);
            let items = self.pages[p].items.as_deref().unwrap_or(&[]);
            if slot >= 2 * items.len() {
                continue;
            }
            stack.push((p, slot + 1));
            let item = &items[slot / 2];
            if slot % 2 == 0 {
                if item.child.is_some() != items[0].child.is_some() {
                    return Err("NTFS index: a node that is half a leaf");
                }
                match item.child {
                    Some(c) => stack.push((c, 0)),
                    None => {
                        leaves.insert(depth);
                    }
                }
            } else if !item.is_end() {
                let name = item.name();
                if names.last().is_some_and(|last| collate(self.up, last, &name) != Ordering::Less) {
                    return Err("NTFS index: names out of order");
                }
                names.push(name);
            } else if items.len() == 1 && p != 0 {
                return Err("NTFS index: a block without entries");
            }
        }
        if leaves.len() != 1 {
            return Err("NTFS index: leaves at different depths");
        }
        let map = self.fs.attributes(dev, self.folder.n)?.into_iter().find(|a| a.kind == ATTR_BITMAP && a.name == "$I30").and_then(|a| a.resident);
        let marked: BTreeSet<u64> = map.iter().flatten().enumerate().flat_map(|(i, b)| (0..8).filter(move |j| b & 1 << j != 0).map(move |j| (i * 8 + j) as u64)).collect();
        let there: BTreeSet<u64> = self.pages.iter().filter_map(|p| p.place).map(|at| at / self.folder.block).collect();
        if marked != there {
            return Err("NTFS index: the bitmap does not match the blocks in use");
        }
        Ok((names.len(), there.len(), leaves.first().map_or(0, |d| d + 1)))
    }
}
