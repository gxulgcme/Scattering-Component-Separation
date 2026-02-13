Project Composition and Dependencies of DRImageFilters

1. Project Overview
DRImageFilters is a C# .NET 8.0 console application designed for processing and enhancing industrial X-ray images, primarily in DICOM format. The project implements advanced image enhancement algorithms, quality metric evaluation, and batch processing capabilities. It outputs enhanced DICOM images and generates Excel reports containing quantitative quality assessments.

2. Project File Configuration
The project is configured as an executable targeting .NET 8.0. Key settings include:

Enablement of implicit usings and nullable reference types.

Allowance of unsafe code blocks for low-level memory operations.

Base output path set to ..\BIN\.

Inclusion of multiple test DICOM files (extension .diconde) copied to the output directory.

3. Dependencies and External Libraries
The project utilizes the following NuGet packages:

fo-dicom.NetCore (v4.0.8): Facilitates reading, writing, and manipulation of DICOM medical imaging files.

MiniExcel (v2.0.0-preview.2): Enables efficient export of image quality metrics to Excel format.

OpenCvSharp4.Windows (v4.11.0.20250507): Provides .NET bindings to OpenCV for comprehensive image processing operations.

4. Core Components and Functionality

4.1 ImageMetricsCalculator
This static class computes objective image quality metrics:

Peak Signal-to-Noise Ratio (PSNR): Evaluates pixel-level fidelity between original and processed 16-bit grayscale images.

Structural Similarity Index (SSIM): Assesses perceptual similarity based on luminance, contrast, and structure.

Spatial Frequency (SF): Measures image texture and detail by calculating horizontal and vertical gradient magnitudes.

4.2 IndustrialXRayImageEnhancer
This static class implements a physics-based enhancement pipeline for industrial X-ray images:

Theoretical Foundation: Models X-ray transmission, scatter components (Compton and Rayleigh), and material attenuation.

Enhancement Pipeline:

Direct Transmission Matrix Estimation: Separates primary transmission from scatter using material thickness and attenuation models.
Residual Scatter Removal: Eliminates haze via local standard deviation analysis in 5×5 neighborhoods.
Edge Clarity Enhancement: Amplifies gradients at material interfaces using Sobel operators.
Detail Contrast Enhancement: Applies S-curve transformations to local intensity ranges.
DICOM Integration: Provides methods for converting between Mat (OpenCvSharp) and DicomImage (fo-dicom) formats, including grayscale inversion for display consistency.

4.3 IntPtrExtensions
This utility class provides unsafe extension methods for converting primitive arrays (sbyte, byte, short, ushort, int, uint, float, double) to IntPtr pointers, facilitating interoperability with native image data.

4.4 XRay16To8Converter
This static class performs optimized conversion of 16-bit X-ray images to 8-bit depth:

Adaptive Windowing: Calculates window level and width using histogram analysis or block-based statistics.

Lookup Table (LUT) Optimization: Applies gamma correction and contrast enhancement via precomputed LUTs.

Post-Processing: Includes optional CLAHE (Contrast Limited Adaptive Histogram Equalization), sharpening, and noise reduction.

Configurable Parameters: Supports preset configurations (Optimal, HighQuality, Fast) and custom parameterization.

4.5 Program
The entry point orchestrates batch processing:

ImageQualityMetrics Model: Defines a data structure for PSNR, SSIM, spatial frequency, processing time, and image dimensions.

Batch Processing: Iterates through DICOM files (.dcm, .diconde) in a specified directory, applies enhancement, computes metrics, and saves enhanced DICOM files.

Excel Reporting: Exports all quality metrics to an Excel file using MiniExcel.

Resource Management: Ensures proper disposal of image objects and DICOM resources.

5. Execution Flow

The Main method configures input (TestedDICOM) and output (TestedDICOM\outputs) directories.

BatchProcessDicomFiles processes each DICOM file:

Reads the original DICOM image using fo-dicom.

Enhances the image via IndustrialXRayImageEnhancer.EnhanceIndustrialXRay.

Computes quality metrics using ImageMetricsCalculator.

Saves the enhanced DICOM file and logs metrics.

Metrics are aggregated and exported to quality_metrics.xlsx.

6. Key Features

Academic Rigor: Algorithms are grounded in radiographic physics (attenuation, scatter models).

Performance Optimization: Utilizes parallel processing (System.Threading.Tasks.Parallel) and unsafe memory operations.

Modularity: Separation of enhancement, metric calculation, and file I/O concerns.

Extensibility: Configurable parameters allow adaptation to varying image characteristics and application requirements.

7. Usage Context
The application is intended for industrial non-destructive testing (NDT) and scientific imaging, where enhancement of X-ray images improves defect detection and material analysis. The quantitative metrics support objective evaluation of enhancement efficacy.