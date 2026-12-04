# Third-party notices

The `ScuroGuardiano.Ports.MathCore*` packages themselves are licensed under the MIT license (see
`LICENSE`). The base package `ScuroGuardiano.Ports.MathCore` contains only that code.

The engine packages contain compiled code of the third-party works listed below:

* `ScuroGuardiano.Ports.MathCore.Native` ships the native library `math_core_native`
  (`runtimes/<rid>/native/`), built from `rust/native`.
* `ScuroGuardiano.Ports.MathCore.Wasm` embeds the WebAssembly module `math_core_wasi.wasm`,
  built from `rust/wasi`.

All of these works are under permissive licenses. Where a work is offered under a choice of
licenses (e.g. `MIT OR Apache-2.0`), it is used here under the **MIT** license.

Not redistributed, so not covered here: the NuGet dependency
[Wasmtime](https://github.com/bytecodealliance/wasmtime-dotnet) (Apache-2.0 WITH LLVM-exception;
a package reference of the Wasm engine), and the operating system's C runtime, which the native
library links dynamically.

## math-core

<https://github.com/tmke8/math-core>, crates `math-core` and `math-core-renderer-internal`
0.9.0, MIT. This is the library this package ports to .NET.

```
MIT License

Copyright 2020 Hiromu Sugiura

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

Authors listed by the crates: Hiromu Sugiura, Thomas MK (Thomas Kehrenberg).

## Rust crates (MIT)

Each of the following crates is used under the MIT license reproduced at the end of this section,
with the copyright notice given in the table (taken from the crate's license file, or from its
listed authors where the license file has no copyright line). "In" says which artifact contains
it: **N** = native library, **W** = Wasm module.

| crate | version | in | license offered | copyright |
|-------|---------|----|-----------------|-----------|
| bitflags | 2.13.2 | N, W | MIT OR Apache-2.0 | Copyright (c) 2014 The Rust Project Developers |
| cfg-if | 1.0.5 | N | MIT OR Apache-2.0 | Copyright (c) 2014 Alex Crichton |
| dtoa | 1.0.11 | N, W | MIT OR Apache-2.0 | David Tolnay |
| hashbrown | 0.17.2 | N, W | MIT OR Apache-2.0 | Copyright (c) 2016 Amanieu d'Antras |
| itoa | 1.0.19 | N, W | MIT OR Apache-2.0 | David Tolnay |
| kstring | 2.0.5 | N, W | MIT OR Apache-2.0 | Copyright (c) Individual contributors |
| libc | 0.2.191 | N | MIT OR Apache-2.0 | Copyright (c) The Rust Project Developers |
| memchr | 2.8.3 | N, W | Unlicense OR MIT | Copyright (c) 2015 Andrew Gallant |
| percent-encoding | 2.3.2 | N, W | MIT OR Apache-2.0 | Copyright (c) 2013-2025 The rust-url developers |
| phf, phf_shared | 0.14.0 | N, W | MIT | Copyright (c) 2014-2022 Steven Fackler, Yuki Okushi |
| psm | 0.1.32 | N | MIT OR Apache-2.0 | Copyright © 2018, Simonas Kazlauskas |
| rustc-hash | 2.1.3 | N, W | Apache-2.0 OR MIT | The Rust Project Developers |
| serde, serde_core, serde_json | 1.0.229 / 1.0.229 / 1.0.154 | N, W | MIT OR Apache-2.0 | Erick Tryzelaar, David Tolnay |
| siphasher | 1.0.4 | N, W | MIT OR Apache-2.0 | Copyright 2012-2016 The Rust Project Developers. Copyright 2016-2026 Frank Denis. |
| stable-arena | 0.3.0 | N, W | Apache-2.0 OR MIT | Copyright (c) The Rust Project Contributors |
| stacker | 0.1.25 | N | MIT OR Apache-2.0 | Copyright (c) 2014 Alex Crichton |
| static_assertions | 1.1.0 | N, W | MIT OR Apache-2.0 | Copyright (c) 2017 Nikolai Vazquez |
| strum | 0.28.0 | N, W | MIT | Copyright (c) 2019 Peter Glotfelty |
| windows-link, windows-sys | 0.2.1 / 0.61.2 | N (Windows) | MIT OR Apache-2.0 | Copyright (c) Microsoft Corporation. |
| zmij | 1.0.23 | N, W | MIT | David Tolnay |
| Rust standard library (`core`, `alloc`, `std`) | 1.97.0 | N, W | MIT OR Apache-2.0 | Copyright (c) The Rust Project Contributors |

Crates used only at build time (proc-macros such as `serde_derive`, `strum_macros`,
`phf_macros`, and build helpers such as `cc`) generate or compile code but are not themselves part
of the artifacts.

```
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## wasi-libc

<https://github.com/WebAssembly/wasi-libc>, **Wasm module only**: linked into every `wasm32-wasip1` program by the Rust
toolchain. wasi-libc as a whole is offered under Apache-2.0 WITH LLVM-exception, Apache-2.0 or MIT
(used here under MIT, text above). Portions are derived from third-party works under their own
licenses:

* `dlmalloc` – CC0 (public domain), no notice required.
* `musl` – MIT:

  ```
  Copyright © 2005-2020 Rich Felker, et al.
  ```

  (license text as above)

* `cloudlibc` – BSD-2-Clause:

  ```
  Copyright (c) 2015-2017 Nuxi (https://nuxi.nl/) and contributors.

  Redistribution and use in source and binary forms, with or without
  modification, are permitted provided that the following conditions
  are met:
  1. Redistributions of source code must retain the above copyright
     notice, this list of conditions and the following disclaimer.
  2. Redistributions in binary form must reproduce the above copyright
     notice, this list of conditions and the following disclaimer in the
     documentation and/or other materials provided with the distribution.

  THIS SOFTWARE IS PROVIDED BY THE AUTHOR AND CONTRIBUTORS ``AS IS'' AND
  ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
  IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
  ARE DISCLAIMED.  IN NO EVENT SHALL THE AUTHOR OR CONTRIBUTORS BE LIABLE
  FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
  DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS
  OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION)
  HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
  LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY
  OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF
  SUCH DAMAGE.
  ```

## Keeping this file current

When `rust/Cargo.lock` changes, regenerate the crate lists (run in `rust/`):

```bash
cargo tree -p math_core_wasi --target wasm32-wasip1 -e normal,no-proc-macro --prefix none -f '{p} | {l}'
```

```bash
for t in x86_64-unknown-linux-gnu aarch64-apple-darwin x86_64-pc-windows-msvc; do cargo tree -p math_core_native --target $t -e normal,no-proc-macro --prefix none -f '{p} | {l}'; done | sort -u
```
