using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Enamel.Analyzers;

internal static class SymbolExtensions
{
    // Roslyn 4.4, the oldest supported version, has no SyntaxKind for extension blocks.
    internal static bool IsExtensionMethod(this IMethodSymbol method) =>
        method.IsExtensionMethod ||
        method.DeclaringSyntaxReferences.Any(reference =>
            reference.GetSyntax() is MethodDeclarationSyntax declaration &&
            declaration.Parent?.Kind().ToString() == "ExtensionBlockDeclaration");

    internal static bool IsVisibleOutsideAssembly(this INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            if (current.IsFileLocal ||
                current.DeclaredAccessibility is not
                    (Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal or Accessibility.NotApplicable) ||
                current is
                {
                    DeclaredAccessibility: Accessibility.NotApplicable,
                    ContainingType: not { TypeKind: TypeKind.Interface },
                })
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsNonSealedRecordCopyConstructor(this ISymbol symbol) =>
        symbol is IMethodSymbol
        {
            MethodKind: MethodKind.Constructor,
            ContainingType: { IsRecord: true, TypeKind: TypeKind.Class, IsSealed: false } containingType,
            Parameters.Length: 1,
        } method &&
        SymbolEqualityComparer.Default.Equals(method.Parameters[0].Type.OriginalDefinition, containingType.OriginalDefinition);

    internal static bool IsRequiredAttributeMember(this ISymbol symbol, INamedTypeSymbol containingType) =>
        containingType.DerivesFrom("System.Attribute") &&
        symbol switch
        {
            IFieldSymbol field => field is { IsStatic: false, IsReadOnly: false },
            IPropertySymbol property => property is
            {
                IsStatic: false,
                IsIndexer: false,
                GetMethod.DeclaredAccessibility: Accessibility.Public,
                SetMethod.DeclaredAccessibility: Accessibility.Public,
            },
            _ => false,
        };

    internal static bool HasHttpMethodAttribute(this ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass.DerivesFrom("Microsoft.AspNetCore.Mvc.Routing.HttpMethodAttribute"))
            {
                return true;
            }
        }

        return false;
    }

    private static bool DerivesFrom(this INamedTypeSymbol? namedTypeSymbol, string typeName)
    {
        for (var type = namedTypeSymbol; type is not null; type = type.BaseType)
        {
            if (type.ToDisplayString() == typeName)
            {
                return true;
            }
        }

        return false;
    }

    internal static bool ImplementsInterface(this ISymbol symbol, INamedTypeSymbol containingType)
    {
        var hasExplicitImplementation = symbol switch
        {
            IMethodSymbol method => method.ExplicitInterfaceImplementations.Length > 0,
            IPropertySymbol property => property.ExplicitInterfaceImplementations.Length > 0,
            IEventSymbol @event => @event.ExplicitInterfaceImplementations.Length > 0,
            _ => false,
        };

        if (hasExplicitImplementation)
        {
            return true;
        }

        foreach (var @interface in containingType.AllInterfaces)
        {
            foreach (var member in @interface.GetMembers())
            {
                if (containingType.FindImplementationForInterfaceMember(member) is { } implementation &&
                    SymbolEqualityComparer.Default.Equals(implementation.OriginalDefinition, symbol.OriginalDefinition))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool OverridesPublicBaseMember(this ISymbol symbol) =>
        symbol switch
        {
            IMethodSymbol method => method.OverriddenMethod?.DeclaredAccessibility is Accessibility.Public,
            IPropertySymbol property => property.OverriddenProperty?.DeclaredAccessibility is Accessibility.Public,
            IEventSymbol @event => @event.OverriddenEvent?.DeclaredAccessibility is Accessibility.Public,
            _ => false,
        };
}
