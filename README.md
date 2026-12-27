# Wallpaper Mood

> **Este projeto agora faz parte do [Cadência](https://github.com/brnmadalena/cadencia).**
>
> A partir da versão 2.0, o Cadência inclui os temas, a reserva, os favoritos e a troca de papel de parede, com controle pelo tablet e licença MIT. [Baixe o Cadência](https://github.com/brnmadalena/cadencia/releases/latest) e siga as [instruções de migração](https://github.com/brnmadalena/cadencia#migrar-do-wallpaper-mood). Sua biblioteca é mantida.
>
> Este repositório está arquivado e não recebe atualizações. O Wallpaper Mood 1.1 funciona sozinho ou com o [Cadência 1.5](https://github.com/brnmadalena/cadencia/releases/tag/v1.5.0). As instruções abaixo se referem a essa versão.

Troque o papel de parede a cada login no Windows. Escolha os temas, ajuste a frequência de cada um e mantenha uma reserva de imagens para os dias sem internet.

**Windows 10 e 11 x64** · Interface em português · Instalação por usuário

## Baixar e instalar

[Baixar instalador](https://github.com/brnmadalena/wallpaper-mood/releases/latest/download/Instalar-WallpaperMood.exe) · [Versão portátil](https://github.com/brnmadalena/wallpaper-mood/releases/latest/download/WallpaperMood.exe) · [Versões e hashes SHA-256](https://github.com/brnmadalena/wallpaper-mood/releases)

1. Abra **Instalar-WallpaperMood.exe** e escolha se deseja trocar o papel de parede ao entrar no Windows.
2. Clique em **Instalar e abrir**. O aplicativo cria um atalho no menu Iniciar.
3. Em **Meus Moods**, ajuste os temas e salve. Para experimentar a primeira imagem antes do próximo login, clique em **Aplicar imagem**.

A versão portátil pode ser executada diretamente. Se ativar a inicialização automática, mantenha o executável na mesma pasta. Os executáveis desta versão não têm assinatura digital. Para conferir um download, use `Get-FileHash .\Instalar-WallpaperMood.exe -Algorithm SHA256` no PowerShell e compare o resultado com o arquivo `SHA256SUMS.txt` da mesma versão.

## Uso

- Abra **Wallpaper Mood** pelo menu Iniciar. A primeira execução mostra uma prévia. **Aplicar imagem** altera o desktop imediatamente. Com a inicialização ativa, a troca ocorre ao entrar no Windows. Desbloquear a tela ou voltar da suspensão não é um novo login.
- Em **Meus Moods**, ajuste os pesos e clique em **Salvar alterações**. Zero desativa um tema. O app escolhe um tema principal pelos pesos e pode combinar dois temas ativos na mesma busca. Se não encontrar resultados, tenta o principal sozinho. O contexto, a proporção da tela e os favoritos também influenciam a seleção.
- Para guardar os pesos para outro dia, preencha **Nome opcional** antes de salvar. O nome fica neste computador e serve apenas para identificar a mistura. Para reutilizá-la, clique em **Carregar** e depois em **Salvar alterações**. Temas personalizados criados na versão anterior continuam disponíveis.
- Em **Fontes**, o Wallhaven usa a classificação SFW por padrão. O filtro depende das tags disponíveis. Bing e a seleção pública do Wallpaper Abyss acrescentam variedade fora dos temas. Para seguir exclusivamente os Moods sem usar chave, deixe apenas Wallhaven ativo. A pasta local lê JPG e PNG diretamente na pasta, sem verificar o conteúdo. Os originais nunca são excluídos.
- O Wallpaper Abyss oferece uma seleção pública limitada. Para buscas por Mood nessa fonte, configure uma chave pessoal do [Alpha Coders](https://api.alphacoders.com/api/instructions). A chave é protegida por DPAPI na conta do Windows.
- Em **Ajustes**, configure uma imagem por tela, a qualidade mínima e horários adicionais como `08:00, 13:30, 19:00`. O padrão usa uma imagem que atenda às duas dimensões máximas dos monitores. Com telas independentes, use o botão de monitor no Início para alternar a prévia.
- O contexto combina manhã, noite, sexta-feira e inverno. O clima é opcional. Quando ativado, o [Open-Meteo](https://open-meteo.com/) recebe o nome da cidade e as coordenadas do primeiro resultado. Confira a cidade exibida na página inicial. Favoritos e descartes ajustam os pesos localmente.
- Em **Ajustes → Automação**, **Minimizar para a bandeja do sistema** vem ativado. Para manter a janela minimizada na barra de tarefas, desmarque a opção e clique em **Salvar alterações**. O botão de fechar continua enviando o aplicativo à bandeja nos dois casos.
- **F5** troca a imagem. Para reabrir a janela, clique duas vezes no ícone perto do relógio, que também pode estar no menu de ícones ocultos. Para encerrar, clique com o botão direito no ícone e escolha **Sair**.
- Para atualizar ou desinstalar, encerre o app e abra novamente **Instalar-WallpaperMood.exe**. A desinstalação preserva imagens e preferências. A versão portátil compartilha os dados da mesma conta.

## Reserva e histórico

### Integração com o Cadência

Baixe o [Cadência 1.5 ou mais recente](https://github.com/brnmadalena/cadencia/releases/latest) e habilite **Fundos** na janela do programa no PC.

Com os dois aplicativos atualizados e abertos na mesma conta do Windows, use **Fundos** no tablet pareado ao Cadência para visualizar prévias, marcar favoritos e trocar imagens. **Trocar agora** segue as regras da reserva. O controle por tela usa a opção de fundos diferentes por monitor. A comunicação entre aplicativos usa um canal restrito à conta local. O Cadência usa HTTP na rede local, portanto use apenas uma rede de confiança. Para bloquear a integração, desmarque **Permitir controle pelo Cadência** em **Ajustes** e salve.

### Arquivos locais

Os dados ficam em `%LOCALAPPDATA%\WallpaperMood`. A reserva tem meta de dez imagens. A troca automática exclui arquivos conhecidos pelo identificador ou SHA-256. Se a reserva acabar e nenhuma fonte oferecer itens novos, o app mantém o papel de parede e tenta novamente em dez minutos enquanto estiver aberto. Fotos visualmente iguais salvas em arquivos diferentes podem reaparecer.

A biblioteca conserva favoritos, imagens atuais e as 60 imagens recentes não favoritas. O histórico exibe o último uso de cada arquivo disponível. O limite por arquivo é 32 MiB e 75 megapixels. A classificação, a resolução e os bloqueios podem reduzir a oferta. Atribuições de envio identificam o usuário que publicou a imagem, que pode ser diferente do autor.

## Compilação e testes

O projeto usa C#, WPF, SQLite do Windows e a interface nativa `IDesktopWallpaper`. Use o PowerShell na raiz do projeto. O script usa o compilador do .NET Framework 4.x do Windows e não baixa pacotes. Os executáveis ficam na pasta `dist`.

```powershell
.\build.ps1
.\build\Tests.exe
.\build\Tests.exe tray
.\build\Tests.exe live
.\build\Tests.exe cached windows
```

O teste local usa arquivos da pasta de papéis de parede do Windows. A opção `tray` testa a minimização e a restauração da janela. O teste `live` consulta os serviços e cria uma biblioteca isolada em `build\live`. O modo `cached` reaproveita essa biblioteca. A opção `windows` verifica as telas conectadas e cria um atalho temporário dentro da pasta de testes. As simulações não aplicam imagens ao desktop.

O atalho na pasta Inicializar passa `--login` para trocar sem abrir a janela. O argumento `--prepare` apenas completa a reserva e encerra. O instalador aceita `--install-login` para instalar com inicialização ativa sem abrir a interface.
