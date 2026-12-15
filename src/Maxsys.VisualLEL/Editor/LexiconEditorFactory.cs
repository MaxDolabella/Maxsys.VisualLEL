using System;
using System.Runtime.InteropServices;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using IOleServiceProvider = Microsoft.VisualStudio.OLE.Interop.IServiceProvider;

namespace Maxsys.VisualLEL.Editor;

/// <summary>
/// Fábrica do editor de arquivos <c>.lel</c>. O Visual Studio chama esta classe quando o
/// usuário abre um <c>.lel</c>; ela devolve a aba (o <see cref="LexiconEditorPane"/>).
/// </summary>
[Guid(PackageGuids.EDITOR_FACTORY_STRING)]
public sealed class LexiconEditorFactory : IVsEditorFactory
{
    private readonly VisualLelPackage _package;

    public LexiconEditorFactory(VisualLelPackage package)
    {
        _package = package;
    }

    public int SetSite(IOleServiceProvider psp) => VSConstants.S_OK;

    public int Close() => VSConstants.S_OK;

    /// <summary>
    /// O VS pergunta "você sabe mostrar este arquivo deste jeito?". O editor só tem uma
    /// visão, então aceita os jeitos genéricos e recusa o resto (ex.: "ver como código").
    /// </summary>
    public int MapLogicalView(ref Guid rguidLogicalView, out string? pbstrPhysicalView)
    {
        pbstrPhysicalView = null;

        bool isSupported = rguidLogicalView == VSConstants.LOGVIEWID_Primary
            || rguidLogicalView == VSConstants.LOGVIEWID_Any
            || rguidLogicalView == VSConstants.LOGVIEWID_Designer;

        return isSupported ? VSConstants.S_OK : VSConstants.E_NOTIMPL;
    }

    public int CreateEditorInstance(
        uint grfCreateDoc,
        string pszMkDocument,
        string pszPhysicalView,
        IVsHierarchy pvHier,
        uint itemid,
        IntPtr punkDocDataExisting,
        out IntPtr ppunkDocView,
        out IntPtr ppunkDocData,
        out string? pbstrEditorCaption,
        out Guid pguidCmdUI,
        out int pgrfCDW)
    {
        ThreadHelper.ThrowIfNotOnUIThread();

        ppunkDocView = IntPtr.Zero;
        ppunkDocData = IntPtr.Zero;
        pbstrEditorCaption = null;
        pguidCmdUI = PackageGuids.EditorFactory;
        pgrfCDW = 0;

        // O arquivo já está aberto por outro editor (ex.: como texto): este editor não sabe
        // compartilhar os dados com ele. O VS oferece fechar o outro e tentar de novo.
        if (punkDocDataExisting != IntPtr.Zero)
        {
            return VSConstants.VS_E_INCOMPATIBLEDOCDATA;
        }

        // Editor de visão única: o mesmo objeto é a tela (DocView) e os dados (DocData).
        var pane = new LexiconEditorPane(_package);
        ppunkDocView = Marshal.GetIUnknownForObject(pane);
        ppunkDocData = Marshal.GetIUnknownForObject(pane);
        pbstrEditorCaption = "";

        return VSConstants.S_OK;
    }
}
