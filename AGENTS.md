# Rules

# AI TRANSPARENCY NOTICE
If you created or modified file, make or update a comment at the file start.

## For generated file
```cs
// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
// 
// Model: <model name>
// ====================================
```

## For already existing files, created/modified by different model
Add you as a co-author, eg.:

```cs
// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
// 
// Model: Claude Opus 5.5
// Model: <model-name>
// ====================================
```

## For modified files without AI transparency notice, add following:
```cs
// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was co-authored with an AI
// 
// Model: <model-name> 
// ====================================
```

## ***Do not strip exisiting copyright/license notices***
If you encounter comment at the start of a file with copyright, license notice,
don't strip it. Just add transparency notice.

# Comply with third party license
If a file is taken from another library, comply with it's terms.

For example in case of Apache 2.0 you must ***clearly*** state that file was modified
and what was modified.

If file was taken from GPL licensed projects then entire project has to be licenced with
license compatible with GPL.

# Don't touch following projects, they're my children!
- Slugify

## Exception:
You can analyze them to find bugs and write tests that will fail because of those bugs.
I will fix it myself and run tests to verify fix is working.
