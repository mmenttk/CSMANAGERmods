"""Minimal pure-Python ECMA-335 (.NET Assembly) metadata & IL disassembler."""
import struct
import sys
from pathlib import Path


class DotNetReader:
    def __init__(self, path: str):
        self.data = Path(path).read_bytes()
        self._parse_pe()
        self._parse_clr()
        self._parse_tables()

    def _u16(self, off: int) -> int:
        return struct.unpack_from("<H", self.data, off)[0]

    def _u32(self, off: int) -> int:
        return struct.unpack_from("<I", self.data, off)[0]

    def _u64(self, off: int) -> int:
        return struct.unpack_from("<Q", self.data, off)[0]

    def _parse_pe(self):
        e_lfanew = self._u32(0x3C)
        coff = e_lfanew + 4
        num_sec = self._u16(coff + 2)
        opt_size = self._u16(coff + 16)
        opt = coff + 20
        magic = self._u16(opt)
        dd_off = opt + (96 if magic == 0x10B else 112)
        self.cli_rva, self.cli_size = struct.unpack_from("<II", self.data, dd_off + 14 * 8)
        sec_off = opt + opt_size
        self.sections = []
        for i in range(num_sec):
            o = sec_off + i * 40
            vsize, vrva, rsize, rptr = struct.unpack_from("<IIII", self.data, o + 8)
            self.sections.append((vrva, max(vsize, rsize), rptr))

    def rva_to_off(self, rva: int) -> int:
        for vrva, vsize, rptr in self.sections:
            if vrva <= rva < vrva + vsize:
                return rptr + (rva - vrva)
        raise ValueError(f"Bad RVA {hex(rva)}")

    def _parse_clr(self):
        cli_off = self.rva_to_off(self.cli_rva)
        meta_rva, meta_size = struct.unpack_from("<II", self.data, cli_off + 8)
        meta_off = self.rva_to_off(meta_rva)
        ver_len = self._u32(meta_off + 12)
        pos = meta_off + 16 + ver_len
        pos = (pos + 3) & ~3
        num_streams = self._u16(pos + 2)
        pos += 4
        self.streams = {}
        for _ in range(num_streams):
            s_off, s_size = struct.unpack_from("<II", self.data, pos)
            pos += 8
            end = self.data.index(b"\x00", pos)
            name = self.data[pos:end].decode("ascii", "replace")
            pos = ((end + 1) + 3) & ~3
            self.streams[name] = (meta_off + s_off, s_size)
        self.str_off, self.str_size = self.streams["#Strings"]
        self.us_off, self.us_size = self.streams["#US"]
        self.blob_off, self.blob_size = self.streams["#Blob"]
        self.tbl_off, self.tbl_size = self.streams["#~"]

    def get_str(self, idx: int) -> str:
        if idx == 0:
            return ""
        start = self.str_off + idx
        end = self.data.index(b"\x00", start)
        return self.data[start:end].decode("utf-8", "replace")

    def get_us(self, idx: int) -> str:
        if idx == 0 or idx >= self.us_size:
            return ""
        p = self.us_off + idx
        b0 = self.data[p]
        if (b0 & 0x80) == 0:
            ln, h = b0, 1
        elif (b0 & 0xC0) == 0x80:
            ln, h = ((b0 & 0x3F) << 8) | self.data[p + 1], 2
        else:
            ln, h = ((b0 & 0x1F) << 24) | (self.data[p + 1] << 16) | (self.data[p + 2] << 8) | self.data[p + 3], 4
        raw = self.data[p + h : p + h + max(0, ln - 1)]
        return raw.decode("utf-16le", "replace")

    def _parse_tables(self):
        t = self.tbl_off
        heaps = self.data[t + 6]
        valid = self._u64(t + 8)
        self.str_idx_sz = 4 if (heaps & 1) else 2
        self.guid_idx_sz = 4 if (heaps & 2) else 2
        self.blob_idx_sz = 4 if (heaps & 4) else 2
        p = t + 24
        self.counts = {}
        for tid in range(64):
            if (valid >> tid) & 1:
                self.counts[tid] = self._u32(p)
                p += 4
            else:
                self.counts[tid] = 0

        def sz(tid):
            return 4 if self.counts.get(tid, 0) >= 65536 else 2

        def csz(tids):
            bits = (len(tids) - 1).bit_length()
            thresh = 1 << (16 - bits)
            return 4 if any(self.counts.get(x, 0) >= thresh for x in tids) else 2

        # Coded index tables
        TypeDefOrRef = [0x02, 0x01, 0x1B]
        ResolutionScope = [0x00, 0x1A, 0x23, 0x01]
        MemberRefParent = [0x02, 0x01, 0x1A, 0x06, 0x1B]
        MethodDefOrRef = [0x06, 0x0A]
        HasConstant = [0x04, 0x08, 0x17]
        CustomAttributeType = [0xFF, 0xFF, 0x06, 0x0A, 0xFF]
        HasCustomAttribute = [0x06, 0x04, 0x01, 0x02, 0x08, 0x09, 0x0A, 0x00, 0x0E, 0x17, 0x14, 0x11, 0x1A, 0x1B, 0x20, 0x23, 0x26, 0x27, 0x28, 0x2A, 0x2C, 0x2B]
        HasFieldMarshal = [0x04, 0x08]
        HasDeclSecurity = [0x02, 0x06, 0x20]
        HasSemantics = [0x14, 0x17]
        Implementation = [0x26, 0x23, 0x27]
        TypeOrMethodDef = [0x02, 0x06]

        S = self.str_idx_sz
        G = self.guid_idx_sz
        B = self.blob_idx_sz

        schemas = {
            0x00: [("H", 2), ("S", S), ("G", G), ("G", G), ("G", G)],  # Module
            0x01: [("C", csz(ResolutionScope)), ("S", S), ("S", S)],  # TypeRef
            0x02: [("I", 4), ("S", S), ("S", S), ("C", csz(TypeDefOrRef)), ("F", sz(0x04)), ("M", sz(0x06))],  # TypeDef
            0x04: [("H", 2), ("S", S), ("B", B)],  # Field
            0x06: [("I", 4), ("H", 2), ("H", 2), ("S", S), ("B", B), ("P", sz(0x08))],  # MethodDef
            0x08: [("H", 2), ("H", 2), ("S", S)],  # Param
            0x09: [("C", sz(0x02)), ("C", csz(TypeDefOrRef))],  # InterfaceImpl
            0x0A: [("C", csz(MemberRefParent)), ("S", S), ("B", B)],  # MemberRef
            0x0B: [("H", 2), ("C", csz(HasConstant)), ("B", B)],  # Constant
            0x0C: [("C", csz(HasCustomAttribute)), ("C", csz(CustomAttributeType)), ("B", B)],  # CustomAttribute
            0x0D: [("C", csz(HasFieldMarshal)), ("B", B)],
            0x0E: [("H", 2), ("C", csz(HasDeclSecurity)), ("B", B)],
            0x0F: [("H", 2), ("I", 4), ("C", sz(0x02))],
            0x10: [("I", 4), ("F", sz(0x04))],
            0x11: [("B", B)],  # StandAloneSig
            0x12: [("C", sz(0x02)), ("E", sz(0x14))],
            0x14: [("H", 2), ("S", S), ("C", csz(TypeDefOrRef))],
            0x15: [("C", sz(0x02)), ("P", sz(0x17))],
            0x17: [("H", 2), ("S", S), ("B", B)],
            0x18: [("H", 2), ("M", sz(0x06)), ("C", csz(HasSemantics))],
            0x19: [("C", sz(0x02)), ("C", csz(MethodDefOrRef)), ("C", csz(MethodDefOrRef))],
            0x1A: [("S", S)],
            0x1B: [("B", B)],  # TypeSpec
            0x1C: [("H", 2), ("C", csz([0x04, 0x06])), ("S", S), ("I", sz(0x1A))],
            0x1D: [("I", 4), ("F", sz(0x04))],
            0x20: [("I", 4), ("H", 8), ("I", 4), ("B", B), ("S", S), ("S", S)],
            0x23: [("H", 8), ("I", 4), ("B", B), ("S", S), ("S", S), ("B", B)],
            0x26: [("I", 4), ("S", S), ("B", B)],
            0x27: [("C", csz(Implementation)), ("S", S), ("S", S), ("I", 4)],
            0x28: [("C", csz(Implementation)), ("S", S), ("I", 4)],
            0x29: [("C", sz(0x02)), ("C", sz(0x02))],
            0x2A: [("H", 2), ("H", 2), ("C", csz(TypeOrMethodDef)), ("S", S)],
            0x2B: [("C", csz(MethodDefOrRef)), ("B", B)],
            0x2C: [("C", sz(0x2A)), ("C", csz(TypeDefOrRef))],
        }

        self.tables = {}
        for tid in range(64):
            cnt = self.counts[tid]
            if cnt == 0:
                self.tables[tid] = []
                continue
            sch = schemas[tid]
            rows = []
            for _ in range(cnt):
                row = []
                for _, width in sch:
                    if width == 2:
                        val = self._u16(p)
                    elif width == 4:
                        val = self._u32(p)
                    elif width == 8:
                        val = self._u64(p)
                    else:
                        raise ValueError(width)
                    p += width
                    row.append(val)
                rows.append(row)
            self.tables[tid] = rows

    def build_index(self):
        self.typedefs = []
        td_rows = self.tables[0x02]
        m_rows = self.tables[0x06]
        f_rows = self.tables[0x04]
        for idx, row in enumerate(td_rows):
            name = self.get_str(row[1])
            ns = self.get_str(row[2])
            f_start = row[4] - 1
            f_end = (td_rows[idx + 1][4] - 1) if idx + 1 < len(td_rows) else len(f_rows)
            m_start = row[5] - 1
            m_end = (td_rows[idx + 1][5] - 1) if idx + 1 < len(td_rows) else len(m_rows)
            full = f"{ns}.{name}" if ns else name
            self.typedefs.append({
                "idx": idx + 1, "full": full, "name": name, "ns": ns,
                "f_range": (f_start, f_end), "m_range": (m_start, m_end)
            })
        self.method_owner = {}
        for td in self.typedefs:
            for mi in range(*td["m_range"]):
                self.method_owner[mi + 1] = td["full"]
        self.field_owner = {}
        for td in self.typedefs:
            for fi in range(*td["f_range"]):
                self.field_owner[fi + 1] = td["full"]

    def resolve_token(self, tok: int) -> str:
        tid = tok >> 24
        rid = tok & 0xFFFFFF
        if rid == 0:
            return "null"
        if tid == 0x70:
            return repr(self.get_us(rid))
        if tid == 0x06 and rid <= len(self.tables[0x06]):
            mname = self.get_str(self.tables[0x06][rid - 1][3])
            return f"{self.method_owner.get(rid, '?')}::{mname}"
        if tid == 0x04 and rid <= len(self.tables[0x04]):
            fname = self.get_str(self.tables[0x04][rid - 1][1])
            return f"{self.field_owner.get(rid, '?')}.{fname}"
        if tid == 0x0A and rid <= len(self.tables[0x0A]):
            row = self.tables[0x0A][rid - 1]
            mname = self.get_str(row[1])
            parent_coded = row[0]
            ptag = parent_coded & 7
            prid = parent_coded >> 3
            ptids = [0x02, 0x01, 0x1A, 0x06, 0x1B]
            pt = ptids[ptag]
            pname = "?"
            if pt == 0x01 and prid <= len(self.tables[0x01]):
                pname = self.get_str(self.tables[0x01][prid - 1][1])
            elif pt == 0x02 and prid <= len(self.tables[0x02]):
                pname = self.get_str(self.tables[0x02][prid - 1][1])
            elif pt == 0x1B:
                pname = "TypeSpec"
            return f"{pname}::{mname}"
        if tid == 0x02 and rid <= len(self.tables[0x02]):
            return self.get_str(self.tables[0x02][rid - 1][1])
        if tid == 0x01 and rid <= len(self.tables[0x01]):
            return self.get_str(self.tables[0x01][rid - 1][1])
        if tid == 0x2B and rid <= len(self.tables[0x2B]):
            mr = self.tables[0x2B][rid - 1][0]
            sub_tid = 0x06 if (mr & 1) == 0 else 0x0A
            return self.resolve_token((sub_tid << 24) | (mr >> 1)) + "<...>"
        return hex(tok)

    def dump_method_il(self, method_idx_1based: int):
        row = self.tables[0x06][method_idx_1based - 1]
        rva = row[0]
        name = self.get_str(row[3])
        if rva == 0:
            return f"{self.method_owner.get(method_idx_1based)}::{name} [abstract/extern]"
        off = self.rva_to_off(rva)
        b0 = self.data[off]
        if (b0 & 3) == 2:
            code_size = b0 >> 2
            code_off = off + 1
        else:
            hdr_sz = (self.data[off + 1] >> 4) * 4
            code_size = self._u32(off + 4)
            code_off = off + hdr_sz
        code = self.data[code_off : code_off + code_size]
        return disasm_il(code, self.resolve_token, f"{self.method_owner.get(method_idx_1based)}::{name}")


# Full ECMA-335 single & two-byte opcode table (operand kind)
OP1 = {
    0x00: ("nop", "none"), 0x01: ("break", "none"), 0x02: ("ldarg.0", "none"), 0x03: ("ldarg.1", "none"),
    0x04: ("ldarg.2", "none"), 0x05: ("ldarg.3", "none"), 0x06: ("ldloc.0", "none"), 0x07: ("ldloc.1", "none"),
    0x08: ("ldloc.2", "none"), 0x09: ("ldloc.3", "none"), 0x0A: ("stloc.0", "none"), 0x0B: ("stloc.1", "none"),
    0x0C: ("stloc.2", "none"), 0x0D: ("stloc.3", "none"), 0x0E: ("ldarg.s", "u8"), 0x0F: ("ldarga.s", "u8"),
    0x10: ("starg.s", "u8"), 0x11: ("ldloc.s", "u8"), 0x12: ("ldloca.s", "u8"), 0x13: ("stloc.s", "u8"),
    0x14: ("ldnull", "none"), 0x15: ("ldc.i4.m1", "none"), 0x16: ("ldc.i4.0", "none"), 0x17: ("ldc.i4.1", "none"),
    0x18: ("ldc.i4.2", "none"), 0x19: ("ldc.i4.3", "none"), 0x1A: ("ldc.i4.4", "none"), 0x1B: ("ldc.i4.5", "none"),
    0x1C: ("ldc.i4.6", "none"), 0x1D: ("ldc.i4.7", "none"), 0x1E: ("ldc.i4.8", "none"), 0x1F: ("ldc.i4.s", "i8"),
    0x20: ("ldc.i4", "i32"), 0x21: ("ldc.i8", "i64"), 0x22: ("ldc.r4", "r32"), 0x23: ("ldc.r8", "r64"),
    0x25: ("dup", "none"), 0x26: ("pop", "none"), 0x27: ("jmp", "tok"), 0x28: ("call", "tok"),
    0x29: ("calli", "tok"), 0x2A: ("ret", "none"), 0x2B: ("br.s", "br8"), 0x2C: ("brfalse.s", "br8"),
    0x2D: ("brtrue.s", "br8"), 0x2E: ("beq.s", "br8"), 0x2F: ("bge.s", "br8"), 0x30: ("bgt.s", "br8"),
    0x31: ("ble.s", "br8"), 0x32: ("blt.s", "br8"), 0x33: ("bne.un.s", "br8"), 0x34: ("bge.un.s", "br8"),
    0x35: ("bgt.un.s", "br8"), 0x36: ("ble.un.s", "br8"), 0x37: ("blt.un.s", "br8"),
    0x38: ("br", "br32"), 0x39: ("brfalse", "br32"), 0x3A: ("brtrue", "br32"), 0x3B: ("beq", "br32"),
    0x3C: ("bge", "br32"), 0x3D: ("bgt", "br32"), 0x3E: ("ble", "br32"), 0x3F: ("blt", "br32"),
    0x40: ("bne.un", "br32"), 0x41: ("bge.un", "br32"), 0x42: ("bgt.un", "br32"), 0x43: ("ble.un", "br32"),
    0x44: ("blt.un", "br32"), 0x45: ("switch", "switch"),
    0x46: ("ldind.i1", "none"), 0x47: ("ldind.u1", "none"), 0x48: ("ldind.i2", "none"), 0x49: ("ldind.u2", "none"),
    0x4A: ("ldind.i4", "none"), 0x4B: ("ldind.u4", "none"), 0x4C: ("ldind.i8", "none"), 0x4D: ("ldind.i", "none"),
    0x4E: ("ldind.r4", "none"), 0x4F: ("ldind.r8", "none"), 0x50: ("ldind.ref", "none"),
    0x51: ("stind.ref", "none"), 0x52: ("stind.i1", "none"), 0x53: ("stind.i2", "none"), 0x54: ("stind.i4", "none"),
    0x55: ("stind.i8", "none"), 0x56: ("stind.r4", "none"), 0x57: ("stind.r8", "none"),
    0x58: ("add", "none"), 0x59: ("sub", "none"), 0x5A: ("mul", "none"), 0x5B: ("div", "none"),
    0x5C: ("div.un", "none"), 0x5D: ("rem", "none"), 0x5E: ("rem.un", "none"), 0x5F: ("and", "none"),
    0x60: ("or", "none"), 0x61: ("xor", "none"), 0x62: ("shl", "none"), 0x63: ("shr", "none"),
    0x64: ("shr.un", "none"), 0x65: ("neg", "none"), 0x66: ("not", "none"),
    0x67: ("conv.i1", "none"), 0x68: ("conv.i2", "none"), 0x69: ("conv.i4", "none"), 0x6A: ("conv.i8", "none"),
    0x6B: ("conv.r4", "none"), 0x6C: ("conv.r8", "none"), 0x6D: ("conv.u4", "none"), 0x6E: ("conv.u8", "none"),
    0x6F: ("callvirt", "tok"), 0x70: ("cpobj", "tok"), 0x71: ("ldobj", "tok"), 0x72: ("ldstr", "tok"),
    0x73: ("newobj", "tok"), 0x74: ("castclass", "tok"), 0x75: ("isinst", "tok"), 0x76: ("conv.r.un", "none"),
    0x79: ("unbox", "tok"), 0x7A: ("throw", "none"), 0x7B: ("ldfld", "tok"), 0x7C: ("ldflda", "tok"),
    0x7D: ("stfld", "tok"), 0x7E: ("ldsfld", "tok"), 0x7F: ("ldsflda", "tok"), 0x80: ("stsfld", "tok"),
    0x81: ("stobj", "tok"), 0x8C: ("box", "tok"), 0x8D: ("newarr", "tok"), 0x8E: ("ldlen", "none"),
    0x8F: ("ldelema", "tok"), 0x9A: ("ldelem.ref", "none"), 0xA2: ("stelem.ref", "none"),
    0xA3: ("ldelem", "tok"), 0xA4: ("stelem", "tok"), 0xA5: ("unbox.any", "tok"),
    0xD0: ("ldtoken", "tok"), 0xD1: ("conv.u2", "none"), 0xD2: ("conv.u1", "none"), 0xD3: ("conv.i", "none"),
    0xDD: ("leave", "br32"), 0xDE: ("leave.s", "br8"), 0xE0: ("conv.u", "none"),
}
OP2 = {
    0x00: ("arglist", "none"), 0x01: ("ceq", "none"), 0x02: ("cgt", "none"), 0x03: ("cgt.un", "none"),
    0x04: ("clt", "none"), 0x05: ("clt.un", "none"), 0x06: ("ldftn", "tok"), 0x07: ("ldvirtftn", "tok"),
    0x09: ("ldarg", "u16"), 0x0A: ("ldarga", "u16"), 0x0B: ("starg", "u16"), 0x0C: ("ldloc", "u16"),
    0x0D: ("ldloca", "u16"), 0x0E: ("stloc", "u16"), 0x11: ("endfilter", "none"),
    0x14: ("initobj", "tok"), 0x16: ("constrained.", "tok"), 0x18: ("rethrow", "none"), 0x1C: ("sizeof", "tok"),
}


def disasm_il(code: bytes, resolve, title: str) -> str:
    out = [f"=== {title} (size={len(code)}) ==="]
    i = 0
    while i < len(code):
        off = i
        op = code[i]
        i += 1
        if op == 0xFE:
            op2 = code[i]
            i += 1
            mnem, kind = OP2.get(op2, (f"fe_{op2:02x}", "none"))
        else:
            mnem, kind = OP1.get(op, (f"op_{op:02x}", "none"))
        arg = ""
        if kind == "none":
            pass
        elif kind == "u8":
            arg = str(code[i]); i += 1
        elif kind == "i8":
            arg = str(struct.unpack_from("<b", code, i)[0]); i += 1
        elif kind == "u16":
            arg = str(struct.unpack_from("<H", code, i)[0]); i += 2
        elif kind == "i32":
            arg = str(struct.unpack_from("<i", code, i)[0]); i += 4
        elif kind == "i64":
            arg = str(struct.unpack_from("<q", code, i)[0]); i += 8
        elif kind == "r32":
            arg = f"{struct.unpack_from('<f', code, i)[0]:.4g}"; i += 4
        elif kind == "r64":
            arg = f"{struct.unpack_from('<d', code, i)[0]:.4g}"; i += 8
        elif kind == "br8":
            rel = struct.unpack_from("<b", code, i)[0]; i += 1
            arg = f"IL_{i + rel:04x}"
        elif kind == "br32":
            rel = struct.unpack_from("<i", code, i)[0]; i += 4
            arg = f"IL_{i + rel:04x}"
        elif kind == "tok":
            tok = struct.unpack_from("<I", code, i)[0]; i += 4
            arg = resolve(tok)
        elif kind == "switch":
            n = struct.unpack_from("<I", code, i)[0]; i += 4
            offs = struct.unpack_from(f"<{n}i", code, i); i += 4 * n
            arg = "[" + ", ".join(f"IL_{i + o:04x}" for o in offs) + "]"
        out.append(f"  IL_{off:04x}: {mnem:<14} {arg}")
    return "\n".join(out)


if __name__ == "__main__":
    dll = r"C:\Program Files (x86)\Steam\steamapps\common\CS Manager\CS Manager_Data\Managed\Assembly-CSharp.dll"
    r = DotNetReader(dll)
    r.build_index()
    mode = sys.argv[1]
    if mode == "find":
        pat = sys.argv[2].lower()
        for td in r.typedefs:
            if pat in td["full"].lower():
                print("TYPE:", td["full"])
            for mi in range(*td["m_range"]):
                mname = r.get_str(r.tables[0x06][mi][3])
                if pat in td["full"].lower() or pat in mname.lower():
                    print(f"  [{mi+1}] {td['full']}::{mname}")
    elif mode == "il":
        for mid in sys.argv[2:]:
            print(r.dump_method_il(int(mid)))
