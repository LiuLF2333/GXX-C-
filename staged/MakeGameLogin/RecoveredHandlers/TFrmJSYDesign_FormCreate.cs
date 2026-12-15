using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Surface fields accessed while initializing the JSY design panel.</summary>
public interface IJSYDesignSurfaceFormCreate
{
    Type MessengerClass { get; set; }
    bool Active { get; set; }
    IJSYDesignSelectorFormCreate Selector { get; }
}

/// <summary>Selector property exposed by TJvDesignSurface.</summary>
public interface IJSYDesignSelectorFormCreate
{
    int HandleWidth { get; set; }
}

/// <summary>Virtual-tree operations used by TFrmJSYDesign.FormCreate.</summary>
public interface IJSYObjectTreeFormCreate
{
    int NodeDataSize { get; set; }
    object AddChild(object? parent);
    JSYObjectEntryFormCreate GetNodeData(object node);
    void SetExpanded(object node, bool expanded);
}

/// <summary>The two fields stored in the tree's 8-byte node data block.</summary>
public sealed class JSYObjectEntryFormCreate
{
    public string Name { get; set; } = string.Empty;
    public object? Control { get; set; }
}

/// <summary>
/// Explicit host boundary for the form fields and the separately recovered recursive helper.
/// The messenger class is a class reference, while form, panel and node values preserve the
/// exact object identities passed by the Delphi event.
/// </summary>
public interface ITFrmJSYDesignFormCreateHost
{
    object FormInstance { get; }
    object PaintPanel { get; }
    Type WinControlHookMessengerClass { get; }
    IJSYDesignSurfaceFormCreate DesignSurface { get; }
    IJSYObjectTreeFormCreate ObjectTree { get; }
    void AddObjectsToTree(object formInstance, object control, object parentNode);
}

/// <summary>
/// Replays the recovered TFrmJSYDesign.FormCreate instructions in source order.
/// Adapter exceptions propagate; Delphi has no handler-level recovery around these calls.
/// </summary>
public static class TFrmJSYDesign_FormCreate
{
    public const int ObjectEntryNodeDataSize = 8;
    public const int SelectorHandleWidth = 4;
    public const string RootNodeName = "及时雨界面";

    public static void Execute(ITFrmJSYDesignFormCreateHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        IJSYDesignSurfaceFormCreate surface = host.DesignSurface;
        surface.MessengerClass = host.WinControlHookMessengerClass;
        surface.Active = true;
        surface.Selector.HandleWidth = SelectorHandleWidth;

        IJSYObjectTreeFormCreate tree = host.ObjectTree;
        tree.NodeDataSize = ObjectEntryNodeDataSize;
        object node = tree.AddChild(parent: null);
        JSYObjectEntryFormCreate entry = tree.GetNodeData(node);
        entry.Name = RootNodeName;
        entry.Control = host.PaintPanel;
        host.AddObjectsToTree(host.FormInstance, host.PaintPanel, node);
        tree.SetExpanded(node, expanded: true);
    }
}
