# TRIA Language Support para VSCode / VSCodium

Extensión oficial para el lenguaje **TRIA** (`.tr`):

## Características
1. **Resaltado de sintaxis completo (`syntaxes/tria.tmLanguage.json`)**:
   - Palabras reservadas (`var`, `const`, `fun`, `return`, `repeat`, `foreach`, `in`, `end`, `?`)
   - Tipos de datos (`int`, `string`, `numeric`, `bool`, `dict`)
   - Booleanos (`true`, `false`)
   - Funciones nativas (`write`, `read`) y funciones declaradas/invocadas
   - Cadenas con interpolación (`"{variable}"`), números, operadores (`**`, `%%`, `=>`, `&&`, `||`, `++`)
   - Comentarios de línea (`//`) y bloque multilínea (`/// ... ///`)

2. **Colores personalizables al instante vía `theme.json`**:
   - Ejecuta el comando **`TRIA: Editar Colores (theme.json)`** desde la paleta de comandos (`Ctrl+Shift+P`), o edita directamente `vscode-tria/theme.json`.
   - Al guardar `theme.json`, los colores se aplican en vivo sin cambiar tu tema global del editor.
   - Si prefieres usar un tema completo, también incluye el tema **"TRIA Dark (theme.json)"**.

3. **Botón de Debug y Run para archivos `.tr`**:
   - En cualquier archivo `.tr` aparece el botón de **Run / Debug** en la esquina superior derecha del editor.
   - También puedes presionar **`F5`** para depurar o usar el menú desplegable para:
     - **Debug TRIA File** (ejecuta en *Debug Console*, soporta entrada por consola y marca errores con subrayado rojo en el editor)
     - **Run TRIA File in Terminal** (ejecuta en la Terminal Integrada)
     - **Show Tokens (Lexer)**
     - **Verify Syntax (Parse)**
