# ディレクトリ構成

実装言語は C#(.NET 10)。`src/` 以下を Pass ごと(Frontend / Optimizer / Backend)に分割する。
設計は Clang / LLVM を参考にする。

```
chibikko-cc/
├── Chibikko.slnx
├── src/                            # プロジェクト Chibikko(Exe)
│   ├── Chibikko.csproj
│   ├── Program.cs                  # CLI エントリ
│   ├── Compiler/                   # 名前空間は Chibikko(Compiler 型との衝突を避ける)
│   │   ├── Compiler.cs             # 3 つの Pipeline を順に呼ぶ
│   │   ├── IFrontendPipeline.cs    # ソース → IR
│   │   ├── IOptimizationPipeline.cs # IR → IR
│   │   └── IBackendPipeline.cs     # IR → アセンブリ
│   ├── Common/
│   │   ├── CompileException.cs     # エラー報告(行・列は Offset から計算)
│   │   ├── Type.cs                 # 型の定義、型比較、通常算術変換
│   │   └── Ir/
│   │       ├── Ir.cs               # 関数の一覧(function_table)
│   │       ├── IrFunction.cs       # 関数(シグネチャ・variable_table・body)
│   │       ├── Quadruple.cs        # 四つ組(operation, destination, source1, source2)
│   │       ├── Operand.cs          # オペランド(変数・定数・ラベル・関数)
│   │       ├── OperationType.cs    # 演算子
│   │       ├── IrType.cs           # IR の値の型
│   │       └── Dump.cs             # IR ダンプ(-emit-ir 用)
│   ├── Frontend/
│   │   ├── Token.cs                # TokenKind と Token(Kind, Offset, Length)
│   │   ├── Lexer.cs                # ソース → Token(逐次)
│   │   ├── TokenStream.cs          # Lexer の先読みバッファ(Peek / Consume / Expect)
│   │   ├── Ast.cs                  # AST ノード
│   │   ├── Parser.cs               # Token → 型付き AST(grammar.md と 1:1、SemanticAnalyzer を呼ぶ)
│   │   ├── SemanticAnalyzer.cs     # ActOn*: 型付け、スコープ解決、シグネチャ検査
│   │   ├── IrGenerator.cs          # 型付き AST → IR
│   │   └── FrontendPipeline.cs     # Lexer から IrGenerator までの接続
│   ├── Optimizer/
│   │   ├── OptimizationPipeline.cs # Pass の登録と実行順の管理
│   │   ├── ConstantFolding.cs      # 定数畳み込み
│   │   └── DeadCodeElimination.cs  # 不要コード削除
│   └── Backend/
│       ├── BackendPipeline.cs      # CodeGenerator と RegisterAllocation の接続
│       ├── CodeGenerator.cs        # IR → x86-64 アセンブリ
│       └── RegisterAllocation.cs   # レジスタ割り当て
└── tests/
    └── Chibikko.Tests/             # xUnit
        └── Frontend/               # src/ と同じ階層で分ける(Optimizer/ Backend/ なども同様)
            └── TokenTests.cs
```

名前空間はディレクトリに対応させる(`Chibikko.Frontend` `Chibikko.Common.Ir` など)。
テストは `src/` のディレクトリ構成をなぞって配置し、ファイル名は `<対象の型>Tests.cs`、名前空間は `Chibikko.Tests.<ディレクトリ>` とする。

## 処理の流れ

```
ソース → [Frontend] → IR → [Optimizer] → IR → [Backend] → アセンブリ
```

| 段階 | 入力 | 出力 |
|------|------|------|
| Lexer | ソース文字列 | Token(逐次) |
| Parser + SemanticAnalyzer | Token(逐次) | 型付き AST |
| IrGenerator | 型付き AST | IR |
| Optimizer | IR | IR |
| CodeGenerator | IR | x86-64 アセンブリ |

## 依存関係

```
Program → Compiler(Interface)
   │
   └→ Frontend / Optimizer / Backend → Compiler(Interface), Common.Ir
```

- Frontend / Optimizer / Backend は互いに直接依存しない。3 者とも `Compiler` の Interface と `Common` のみを参照する。`Compiler` は Interface のみに依存し、実装の組み立ては `Program` が行う。
- Optimizer は空でも動作する(IR をそのまま通す)。
- Backend は IR のみを入力とし、AST を参照しない。

## 各層の責務

- Token は種別とソース上の位置(Offset, Length)だけを持つ。リテラルの値変換とサフィックス判定は後段で行う(Clang の方式)。
- Parser は `Lexer.Lex()` で Token を 1 つずつ取得する。Token 列を事前に作らない(Clang の方式)。先読みのバッファは `TokenStream` が持ち、Parser はそれを介して Token を読む。Token 列をまとめて得る `Tokenize()` はテスト側の拡張メソッド(`tests/Chibikko.Tests/Frontend/LexerExtensions.cs`)とする。
- Parser は構文を読み、構文要素ごとに SemanticAnalyzer の `ActOn*` を呼んでノードを受け取る(Clang の `Parser` と `Sema` の関係)。型の判断は SemanticAnalyzer だけが行い、Parser は型を見ない。
- 解析は 1 パスなので、関数は呼び出しより前に定義する必要がある(C と同じ)。再帰呼び出しは本体を読む前にシグネチャを登録して許す。
- 暗黙の型変換は SemanticAnalyzer が `ImplicitCastExpression` として AST に挿入し(Clang の `ImplicitCastExpr`)、IrGenerator が `signextend` `truncate` `inttofloat` などの変換命令に変換する(定数は畳み込む)。Backend は暗黙変換を扱わない。
- IR は講義資料の四つ組(3 番地コード)とする。形式は `(operation, destination, source1, source2)` で、関数ごとに `variable_table`(ローカル変数)と `body`(四つ組の列)を持つ。値は型付き(`i1` `i8` `i16` `i32` `i64` `f32` `f64`)とする。
- 配列は `ValueObject` ではなく `ReferenceObject`(関数ごとの `ReferenceObjects`)としてスタック上に確保する。どちらも抽象基底 `Variable` を継承する。中身には `GetReferencedAddress` で得たアドレスに対する `Load` / `Store` でアクセスし、`ReferenceObject` は生存解析・レジスタ割り当ての対象にならない。
- 制御構造は `label` / `jf` / `jmp` で表す。関数呼び出しは `(call, dst, f)` とし、引数は四つ組の `Arguments` に持たせる。基本ブロックは最適化の段階で `label` / `jf` / `jmp` を境に分割して作る。
- 最初はローカル変数をスタックスロットとして扱う。SSA 化は必要になった時点で Pass として追加する。

## 開発コマンド

```
dotnet build
dotnet test
dotnet run --project src -- <file>
```

アセンブリ → 実行ファイルの変換には `gcc`(または `as` + `ld`)を使う。

## 拡張方針

ファイルが肥大化した場合に、サブディレクトリへ分割する。事前には分割しない。
