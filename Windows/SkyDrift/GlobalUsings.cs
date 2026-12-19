// WPF projects leave System.IO out of the implicit usings (its Path clashes with WPF's Shapes.Path).
global using System.IO;
// The Mac's CGRect and SIMD2<Double> twins win over WPF's and Vortice's types of the same name. Write
// System.Windows.Rect or Vortice.Mathematics.Rect in full where those are meant.
global using Rect = CozyKit.Rect;
global using Double2 = CozyKit.Double2;
