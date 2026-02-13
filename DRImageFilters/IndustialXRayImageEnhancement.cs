using Dicom;
using Dicom.Imaging;
using Dicom.Imaging.Render;
using Dicom.IO.Buffer;
using OpenCvSharp;
using System;
using System.Runtime.InteropServices;
namespace DRImageFilters
{
    /// <summary>
    /// Theoretical Basis:
    /// 1. Physical principle of X-ray imaging: I_total = I_primary + I_scatterMatrix
    /// 2. Direct transmission component: I_primary = I0 * exp(-∫μ(x)dx)
    /// 3. Haze formation cause: Compton scattering and Rayleigh scattering causing photon direction change.
    /// 4. Haze removal principle: Accurately separating the scattering component based on material density and thickness models.
    /// 5. Edge clarity principle: Gradient preservation at material interfaces.
    /// 6. Detail enhancement principle: Enhancing local attenuation coefficient differences.
    /// </summary>
    public static class IndustrialXRayImageEnhancer
    {
        /// <summary>
        /// Main function for precise enhancement of industrial X-ray images.
        /// Theoretical basis: Scatter separation + Edge-preserving enhancement + Detail reinforcement.
        /// Enhancement objective: Eliminate haze, significantly enhance edge clarity.
        /// </summary>
        public static Mat EnhanceIndustrialXRayImage(
            Mat src16u,
            float edgeEnhanceFactor = 0.1f,
             float detailConstrastEnhanceFactor = 20)
        {
            if (src16u == null || src16u.Empty() || src16u.Type() != MatType.CV_16UC1)
                throw new ArgumentException("Input must be a 16-bit single-channel image.");

            // Convert to 32-bit floating point, normalized to [0,1].
            Mat src32f = new Mat();
            src16u.ConvertTo(src32f, MatType.CV_32F, 1.0 / 65535.0);

            try
            {
                // 1. Estimate the direct transmission matrix.
                // Theoretical basis: Accurate scatter estimation based on material thickness and density models.
                Mat directTransmissionMatrix = EstimateDirectTransmissionMatrix(src32f);

                // 2. Eliminate residual scatter (dehaze) from the direct transmission matrix.
                // Theoretical basis: Removal of residual scatter from the direct transmission matrix based on the local standard deviation of a 5x5 neighborhood, i.e., dehazing based on the local standard deviation of a 5x5 neighborhood.
                Mat residualRemovedDirectTransmissionMatrix = RemoveResidualScatterFromDirectTransmissionMatrixByLocalStdMatrix(directTransmissionMatrix);

                // 3. Enhance edge clarity.
                // Theoretical basis: Enhancing gradients at material interfaces (edges formed by abrupt changes in attenuation coefficient at material interfaces).
                Mat edgeClarityEnhancedMatrix = OptimizeEdgeClarityByGradientMagnitude(residualRemovedDirectTransmissionMatrix, edgeEnhanceFactor);

                // 4. Enhance detail contrast.
                // Theoretical basis: Enhancing local attenuation coefficient differences.
                Mat detailConstrastEnhancedMatrix = OptimizeDetailConstrastUingSCurve(edgeClarityEnhancedMatrix, detailConstrastEnhanceFactor);

                // 5. Normalize and convert to 16-bit grayscale image.
                Mat finalEnhancedMatrix = new Mat();
                Cv2.Normalize(detailConstrastEnhancedMatrix, finalEnhancedMatrix, 0, 65535, NormTypes.MinMax, MatType.CV_16U);

                // Release intermediate resources.
                directTransmissionMatrix.Dispose();
                residualRemovedDirectTransmissionMatrix.Dispose();
                edgeClarityEnhancedMatrix.Dispose();
                detailConstrastEnhancedMatrix.Dispose();

                return finalEnhancedMatrix;
            }
            finally
            {
                src32f.Dispose();
            }
        }

        /// <summary>
        /// Estimates the direct transmission matrix.
        /// Theoretical basis: I_primary = I_total - I_scatterMatrix
        /// Scatter estimation principle: Scatter intensity is related to local attenuation coefficient and material thickness.
        /// Haze removal principle: Multi-layer scatter model for accurate estimation of scatter at different material interfaces.
        /// </summary>
        /// <param name="intensityMatrix">Detector-received industrial X-ray intensity matrix.</param>
        /// <returns>Transmission matrix.</returns>
        private static unsafe Mat EstimateDirectTransmissionMatrix(Mat intensityMatrix)
        {
            int rows = intensityMatrix.Rows;
            int cols = intensityMatrix.Cols;
            Mat directTransmissionMatrix = new Mat(rows, cols, MatType.CV_32F);

            // Calculate attenuation coefficients.
            // Theoretical basis: μ = -ln(I/I0)/equivalent thickness.
            Mat attenuationMatrix = EstimateAttenuationMatrix(intensityMatrix);

            // Estimate material thickness.
            // Theoretical basis: Thickness is related to the integral of attenuation coefficient.
            Mat relativeThicknessMatrix = EstimateMaterialRelativeThickness(attenuationMatrix);

            // Estimate scattering component.
            // Theoretical basis: Multi-layer material scattering model.
            Mat scatterMatrix = EstimateScatterMatrix(intensityMatrix, attenuationMatrix, relativeThicknessMatrix);

            float* intensityMatrixPtr = (float*)intensityMatrix.Data;
            float* scatterMatrixPtr = (float*)scatterMatrix.Data;
            float* directTransmissionMatrixPtr = (float*)directTransmissionMatrix.Data;
            long step = intensityMatrix.Step();

            System.Threading.Tasks.Parallel.For(0, rows, i =>
            {
                float* intensityMatrixRowPtr = (float*)((byte*)intensityMatrixPtr + i * step);
                float* scatterMatrixRowPtr = (float*)((byte*)scatterMatrixPtr + i * step);
                float* directTransmissionMatrixRowPtr = (float*)((byte*)directTransmissionMatrixPtr + i * step);

                for (int j = 0; j < cols; j++)
                {
                    float total = intensityMatrixRowPtr[j];
                    float scatterMatrixValue = scatterMatrixRowPtr[j];

                    // Direct transmission recovery: Direct transmission = Total intensity - Scatter.
                    float direct = total - scatterMatrixValue;

                    // Constraint: Direct transmission is not less than 10% of the total intensity.
                    direct = MathF.Max(total * 0.10f, direct);
                    direct = MathF.Min(total, direct);

                    directTransmissionMatrixRowPtr[j] = direct;
                }
            });

            attenuationMatrix.Dispose();
            relativeThicknessMatrix.Dispose();
            scatterMatrix.Dispose();

            return directTransmissionMatrix;
        }

        /// <summary>
        /// Estimates the industrial X-ray attenuation matrix.
        /// Attenuation coefficient μ is related to material density and atomic number.
        /// Implementation principle: μ = -ln(I/I0), where I0 is the maximum intensity.
        /// </summary>
        /// <param name="intensityMatrix">Detector-received industrial X-ray intensity matrix.</param>
        /// <returns>Industrial X-ray attenuation matrix.</returns>
        private static unsafe Mat EstimateAttenuationMatrix(Mat intensityMatrix)
        {
            int rows = intensityMatrix.Rows;
            int cols = intensityMatrix.Cols;
            Mat attenuationMatrix = new Mat(rows, cols, MatType.CV_32F);

            float* intensityMatrixPtr = (float*)intensityMatrix.Data;
            float* attenuationMatrixPtr = (float*)attenuationMatrix.Data;
            long step = intensityMatrix.Step();

            // Find the maximum intensity as reference intensity I0.
            float maxIntensity = 0.001f;
            for (int i = 0; i < rows; i++)
            {
                float* row = (float*)((byte*)intensityMatrixPtr + i * step);
                for (int j = 0; j < cols; j++)
                {
                    if (row[j] > maxIntensity) maxIntensity = row[j];
                }
            }

            float I0 = MathF.Max(maxIntensity, 0.001f);

            System.Threading.Tasks.Parallel.For(0, rows, i =>
            {
                float* intensityMatrixRowPtr = (float*)((byte*)intensityMatrixPtr + i * step);
                float* attenuationMatrixRowPtr = (float*)((byte*)attenuationMatrixPtr + i * step);

                for (int j = 0; j < cols; j++)
                {
                    float intensityMatrix = MathF.Max(intensityMatrixRowPtr[j], 0.001f);

                    // Attenuation coefficient calculation.
                    // Logarithmic transformation converts intensity to attenuation coefficient.
                    float mu = -MathF.Log(intensityMatrix / I0); // Negation: convert to positive number.
                    attenuationMatrixRowPtr[j] = mu;
                }
            });
            return attenuationMatrix;
        }

        /// <summary>
        /// Estimates the material thickness matrix.
        /// Theoretical basis: In homogeneous materials, thickness is linearly related to the attenuation coefficient.
        /// Implementation principle: Estimates relative thickness based on attenuation coefficients.
        /// </summary>
        /// <param name="attenuationMatrix">Industrial X-ray attenuation matrix.</param>
        /// <returns>Material relative thickness matrix.</returns>
        private static unsafe Mat EstimateMaterialRelativeThickness(Mat attenuationMatrix)
        {
            int rows = attenuationMatrix.Rows;
            int cols = attenuationMatrix.Cols;
            Mat relativeThicknessMatrix = new Mat(rows, cols, MatType.CV_32F);

            float* attenuationMatrixPtr = (float*)attenuationMatrix.Data;
            float* relativeThicknessMatrixPtr = (float*)relativeThicknessMatrix.Data;
            long step = attenuationMatrix.Step();

            // Calculate the average attenuation coefficient.
            float meanAttenuation = 0;
            for (int i = 0; i < rows; i++)
            {
                float* row = (float*)((byte*)attenuationMatrixPtr + i * step);
                for (int j = 0; j < cols; j++)
                {
                    meanAttenuation += row[j];
                }
            }
            meanAttenuation /= (rows * cols);

            System.Threading.Tasks.Parallel.For(0, rows, i =>
            {
                float* attenuationMatrixRowPtr = (float*)((byte*)attenuationMatrixPtr + i * step);
                float* relativeThicknessMatrixRowPtr = (float*)((byte*)relativeThicknessMatrixPtr + i * step);

                for (int j = 0; j < cols; j++)
                {
                    float mu = attenuationMatrixRowPtr[j];

                    // Thickness estimation.
                    // Theoretical basis: Thickness ∝ Attenuation coefficient.
                    // Normalized to the [0,1] range.
                    float relativeThickness = mu / MathF.Max(meanAttenuation, 0.001f);
                    relativeThickness = MathF.Min(1.0f, MathF.Max(0, relativeThickness));

                    relativeThicknessMatrixRowPtr[j] = relativeThickness;
                }
            });

            return relativeThicknessMatrix;
        }
        /// <summary>
        /// Estimates the industrial X-ray scatter factor.
        /// Theoretical basis: Based on global image characteristics and local attenuation properties.
        /// Thick materials exhibit more scatter; thin materials exhibit less scatter.
        /// High-contrast images have less scatter; low-contrast images have more scatter.
        /// </summary>
        /// <param name="meanIntensity">Industrial X-ray intensity mean value.</param>
        /// <param name="stdIntensity">Industrial X-ray intensity standard deviation.</param>
        /// <param name="attenuationMatrix">Industrial X-ray attenuation matrix.</param>
        /// <returns>Industrial X-ray scatter factor.</returns>
        private static unsafe float EstimateScatterFactor(float meanIntensity, float stdIntensity, Mat attenuationMatrix)
        {
            int rows = attenuationMatrix.Rows;
            int cols = attenuationMatrix.Cols;

            // Calculate the average attenuation coefficient.
            float meanAttenuation = 0;
            float* attenuationMatrixPtr = (float*)attenuationMatrix.Data;
            long step = attenuationMatrix.Step();

            for (int i = 0; i < rows; i++)
            {
                float* row = (float*)((byte*)attenuationMatrixPtr + i * step);
                for (int j = 0; j < cols; j++)
                {
                    meanAttenuation += row[j];
                }
            }
            meanAttenuation /= (rows * cols);

            // Scatter factor calculation.
            // Theoretical basis: Low mean intensity (thick materials) leads to a larger scatter factor.
            float baseFactor = 0.20f + 0.35f * (1.0f - meanIntensity);

            // Theoretical basis: High standard deviation (high contrast) leads to a smaller scatter factor.
            float stdAdjustment = 1.0f - MathF.Min(1.0f, stdIntensity * 1.8f);

            // Theoretical basis: High average attenuation (thick materials) leads to a larger scatter factor.
            float attenuationMatrixuationAdjustment = 0.5f + 0.5f * MathF.Min(1.0f, meanAttenuation / 3.0f);

            float factor = baseFactor * (0.7f + 0.3f * stdAdjustment) * attenuationMatrixuationAdjustment;

            // Theoretical basis: Scatter factor is constrained to the range [0.05, 0.50].
            return MathF.Min(0.50f, MathF.Max(0.05f, factor));
        }
        /// <summary>
        /// Estimates the industrial X-ray scattering matrix.
        /// Scattering principle: Scattering intensity has a nonlinear relationship with local attenuation coefficient and material thickness.
        /// </summary>
        /// <param name="intensityMatrix">Detector-received industrial X-ray intensity matrix.</param>
        /// <param name="attenuationMatrix">Industrial X-ray attenuation matrix.</param>
        /// <param name="relativeThicknessMatrix">Material relative thickness matrix.</param>
        /// <returns>Industrial X-ray scattering matrix.</returns>
        private static unsafe Mat EstimateScatterMatrix(
            Mat intensityMatrix,
            Mat attenuationMatrix,
            Mat relativeThicknessMatrix)
        {
            int rows = intensityMatrix.Rows;
            int cols = intensityMatrix.Cols;
            // Scattering matrix.
            Mat scatterMatrix = new Mat(rows, cols, MatType.CV_32F);


            // Calculate image statistical characteristics.
            ///Theoretical basis: Mean reflects overall thickness; standard deviation reflects contrast.
            Mat meanScalar = new Mat();
            Mat stdScalar = new Mat();
            // Calculate mean and standard deviation.
            Cv2.MeanStdDev(intensityMatrix, meanScalar, stdScalar);
            float meanIntensity = (float)meanScalar.At<double>(0);
            float stdIntensity = (float)meanScalar.At<double>(0);

            // Adaptive scatter factor.
            // Theoretical basis: Thick material regions scatter more; high-contrast regions scatter less.
            float scatterMatrixFactor = EstimateScatterFactor(meanIntensity, stdIntensity, attenuationMatrix);

            float* intensityMatrixPtr = (float*)intensityMatrix.Data;
            float* attenuationMatrixPtr = (float*)attenuationMatrix.Data;
            float* relativeThicknessMatrixPtr = (float*)relativeThicknessMatrix.Data;
            float* scatterMatrixPtr = (float*)scatterMatrix.Data;
            long step = intensityMatrix.Step();

            System.Threading.Tasks.Parallel.For(0, rows, i =>
            {
                float* intensityMatrixRowPtr = (float*)((byte*)intensityMatrixPtr + i * step);
                float* attenuationMatrixRowPtr = (float*)((byte*)attenuationMatrixPtr + i * step);
                float* relativeThicknessMatrixRowPtr = (float*)((byte*)relativeThicknessMatrixPtr + i * step);
                float* scatterMatrixRowPtr = (float*)((byte*)scatterMatrixPtr + i * step);

                for (int j = 0; j < cols; j++)
                {
                    float intensityMatrix = intensityMatrixRowPtr[j];
                    float mu = attenuationMatrixRowPtr[j];
                    float t = relativeThicknessMatrixRowPtr[j];

                    // Scatter calculation.
                    // Theoretical basis: Scatter = Intensity × Scatter factor × f(μ) × g(t)
                    // f(μ) = 1 - exp(-k1×μ) Attenuation-related term.
                    // g(t) = t^p Thickness-related term.
                    float attenuationMatrixuationFactor = 1.0f - MathF.Exp(-1.6f * mu);
                    float thicknessFactor = MathF.Pow(t, 0.7f);

                    float scatterMatrixValue = intensityMatrix * scatterMatrixFactor * attenuationMatrixuationFactor * thicknessFactor;

                    // Constraint: Scatter does not exceed 90% of total intensity to avoid over-subtraction causing white patches.
                    scatterMatrixValue = MathF.Max(0, MathF.Min(intensityMatrix * 0.9f, scatterMatrixValue));

                    scatterMatrixRowPtr[j] = scatterMatrixValue;
                }
            });

            return scatterMatrix;
        }


        /// <summary>
        /// Attributes haze formation cause to residual scatter.
        /// Function: Eliminates residual scatter from the industrial X-ray direct transmission matrix.
        /// Principle: Removes residual scatter from the direct transmission matrix based on the local standard deviation of a 5x5 neighborhood, i.e., dehazing based on the local standard deviation of a 5x5 neighborhood.
        /// </summary>
        /// <param name="directTransmissionMatrix">Industrial X-ray direct transmission matrix.</param>
        /// <returns>Direct transmission matrix with residual scatter eliminated.</returns>
        private static unsafe Mat RemoveResidualScatterFromDirectTransmissionMatrixByLocalStdMatrix(Mat directTransmissionMatrix)
        {
            int rows = directTransmissionMatrix.Rows;
            int cols = directTransmissionMatrix.Cols;
            Mat residualRemovedDirectTransmissionMatrix = directTransmissionMatrix.Clone();
            using (Mat localStdMatrix = new Mat(rows, cols, MatType.CV_32F))
            {
                float* directTransmissionMatrixPtr = (float*)directTransmissionMatrix.Data;
                float* cleanedImagePtr = (float*)residualRemovedDirectTransmissionMatrix.Data;
                float* localStdMatrixPtr = (float*)localStdMatrix.Data;
                long step = directTransmissionMatrix.Step();
                System.Threading.Tasks.Parallel.For(0, rows, i => // Calculate local standard deviation based on a 5x5 neighborhood.
                {
                    float* directTransmissionMatrixRowPtr = (float*)((byte*)directTransmissionMatrixPtr + i * step);
                    float* localStdMatrixRowPtr = (float*)((byte*)localStdMatrixPtr + i * step);

                    for (int j = 0; j < cols; j++)
                    {
                        // Calculate the standard deviation of the 5x5 neighborhood.
                        float sum = 0;
                        float sumSq = 0;
                        int count = 0;

                        for (int di = -2; di <= 2; di++)
                        {
                            for (int dj = -2; dj <= 2; dj++)
                            {
                                int ni = i + di;
                                int nj = j + dj;

                                if (ni >= 0 && ni < rows && nj >= 0 && nj < cols)
                                {
                                    float* neighborRow = (float*)((byte*)directTransmissionMatrixPtr + ni * step);
                                    float val = neighborRow[nj];

                                    sum += val;
                                    sumSq += val * val;
                                    count++;
                                }
                            }
                        }

                        float mean = sum / count;
                        float variance = (sumSq / count) - (mean * mean);
                        float stdDev = MathF.Sqrt(MathF.Max(0, variance));
                        localStdMatrixRowPtr[j] = MathF.Sqrt(MathF.Max(0, variance));
                    }
                });
                // Eliminate residual scatter (dehaze) based on the 5x5 neighborhood local standard deviation.
                System.Threading.Tasks.Parallel.For(0, rows, i =>
                {
                    float* directTransmissionMatrixRowPtr = (float*)((byte*)directTransmissionMatrixPtr + i * step);
                    float* cleanedImageRow = (float*)((byte*)cleanedImagePtr + i * step);
                    float* localStdMatrixRowPtr = (float*)((byte*)localStdMatrixPtr + i * step);

                    for (int j = 0; j < cols; j++)
                    {
                        float directTransmissionMatrix = directTransmissionMatrixRowPtr[j];
                        float localStd = localStdMatrixRowPtr[j];
                        // Primary rationale: High standard deviation may indicate residual scatter.
                        // Implementation measure: Reduce intensity in regions with high standard deviation to eliminate residual scatter.
                        cleanedImageRow[j] = directTransmissionMatrix * MathF.Exp(-localStd);
                    }
                });
            }
            return residualRemovedDirectTransmissionMatrix;
        }

        /// <summary>
        /// Function: Enhances material boundary clarity.
        /// Principle: Edges are formed by abrupt changes in attenuation coefficient at material interfaces.
        /// Objective: Enhance gradient magnitude, maintain edge sharpness.
        /// </summary>
        /// <param name="residualRemovedDirectTransmissionMatrix">Direct transmission matrix with residual scatter eliminated.</param>
        /// <param name="edgeEnhanceFactor">Edge enhancement factor. Valid range is [0.0, 0.2]. Empirical value is 0.1.</param>
        /// <returns></returns>
        private static Mat OptimizeEdgeClarityByGradientMagnitude(Mat residualRemovedDirectTransmissionMatrix, float edgeEnhanceFactor)
        {
            // Calculate gradient magnitude.
            // Gradient magnitude reflects material interface intensity.
            using (Mat gradientMagnitude = new Mat())
            using (Mat gradX = new Mat())
            using (Mat gradY = new Mat())
            {
                // Use 3x3 Sobel operator to detect material interfaces (gradients).
                Cv2.Sobel(residualRemovedDirectTransmissionMatrix, gradX, MatType.CV_32F, 1, 0, 3);
                Cv2.Sobel(residualRemovedDirectTransmissionMatrix, gradY, MatType.CV_32F, 0, 1, 3);
                // Calculate gradient magnitude.
                Cv2.Magnitude(gradX, gradY, gradientMagnitude);
                // Enhance edges.
                Mat edgeClarityEnhancedMatrix = new Mat();

                // Apply hybrid method for edge enhancement: residualRemovedDirectTransmissionMatrix * (1 - edgeEnhanceFactor) + gradientMagnitude * edgeEnhanceFactor.
                Cv2.AddWeighted(residualRemovedDirectTransmissionMatrix, 1 - edgeEnhanceFactor, gradientMagnitude, edgeEnhanceFactor, 0, edgeClarityEnhancedMatrix);

                gradientMagnitude.Dispose();

                return edgeClarityEnhancedMatrix;
            }
        }

        /// <summary>
        /// Enhances detail contrast (applies S-curve to enhance detail contrast).
        /// </summary>
        /// <param name="edgeClarityEnhancedMatrix">Edge-enhanced matrix.</param>
        /// <param name="detailConstrastEnhanceFactor">Local contrast enhancement factor. Valid range is [10, 30]. Empirical value is 20.</param>
        /// <returns></returns>
        private static unsafe Mat OptimizeDetailConstrastUingSCurve(Mat edgeClarityEnhancedMatrix, float detailConstrastEnhanceFactor)
        {
            int rows = edgeClarityEnhancedMatrix.Rows;
            int cols = edgeClarityEnhancedMatrix.Cols;
            Mat detailConstrastEnhancedMatrix = edgeClarityEnhancedMatrix.Clone();

            float* edgeClarityEnhancedMatrixPtr = (float*)edgeClarityEnhancedMatrix.Data;
            float* detailConstrastEnhancedMatrixPtr = (float*)detailConstrastEnhancedMatrix.Data;
            long step = edgeClarityEnhancedMatrix.Step();

            System.Threading.Tasks.Parallel.For(0, rows, i =>
            {
                float* edgeClarityEnhancedMatrixRowPtr = (float*)((byte*)edgeClarityEnhancedMatrixPtr + i * step);
                float* detailConstrastEnhancedMatrixRowPtr = (float*)((byte*)detailConstrastEnhancedMatrixPtr + i * step);

                for (int j = 0; j < cols; j++)
                {
                    // Calculate the range of the 5x5 neighborhood.
                    float minVal = float.MaxValue;
                    float maxVal = float.MinValue;

                    for (int di = -2; di <= 2; di++)
                    {
                        for (int dj = -2; dj <= 2; dj++)
                        {
                            int ni = i + di;
                            int nj = j + dj;

                            if (ni >= 0 && ni < rows && nj >= 0 && nj < cols)
                            {
                                float* neighborRow = (float*)((byte*)edgeClarityEnhancedMatrixPtr + ni * step);
                                float val = neighborRow[nj];

                                if (val < minVal) minVal = val;
                                if (val > maxVal) maxVal = val;
                            }
                        }
                    }

                    float currentValue = edgeClarityEnhancedMatrixRowPtr[j];
                    float range = maxVal - minVal;

                    // Calculate normalized position. 1e-6f prevents division by zero.
                    float normalized = (currentValue - minVal) / (range + 1e-6f);

                    // Enhance contrast.
                    // Apply S-curve to enhance detail contrast.
                    // For an image normalized to [0,1], 0.5 is the midpoint.
                    float enhancedValue = 1.0f / (1.0f + MathF.Exp(-detailConstrastEnhanceFactor * (normalized - 0.5f)));

                    // Map back to the original range.
                    enhancedValue = minVal + enhancedValue * range;

                    // Blended enhancement.
                    detailConstrastEnhancedMatrixRowPtr[j] = currentValue * 0.5f + enhancedValue * 0.5f;
                }
            });

            return detailConstrastEnhancedMatrix;
        }

        #region DICOM Support Functions
        /// <summary>
        /// Converts a 16-bit Mat to a Dicom image.
        /// </summary>
        public static unsafe DicomImage Convert16BitMatToDicomImage(Mat _16bitMat)
        {
            int totalBytes = _16bitMat.Cols * _16bitMat.Rows * sizeof(ushort);
            byte[] buffer = new byte[totalBytes];

            Marshal.Copy(_16bitMat.Data, buffer, 0, totalBytes);

            DicomDataset dataset = new DicomDataset();
            dataset.Add(DicomTag.PhotometricInterpretation, PhotometricInterpretation.Monochrome2.Value);
            dataset.Add(DicomTag.Rows, (ushort)_16bitMat.Rows);
            dataset.Add(DicomTag.Columns, (ushort)_16bitMat.Cols);
            dataset.Add(DicomTag.BitsAllocated, (ushort)16);
            dataset.Add(DicomTag.BitsStored, (ushort)16);
            dataset.Add(DicomTag.HighBit, (ushort)15);
            dataset.Add(DicomTag.PixelRepresentation, (ushort)0);
            dataset.Add(DicomTag.SOPClassUID, "1.2.840.10008.5.1.4.1.1.2");
            dataset.Add(DicomTag.SOPInstanceUID, DicomUID.Generate().UID);

            DicomPixelData pixelData = DicomPixelData.Create(dataset, true);
            pixelData.SamplesPerPixel = 1;
            pixelData.PlanarConfiguration = 0;

            MemoryByteBuffer memoryBuffer = new MemoryByteBuffer(buffer);
            pixelData.AddFrame(memoryBuffer);

            return new DicomImage(dataset);
        }

        /// <summary>
        /// DICOM image enhancement extension method.
        /// </summary>
        public static (Mat, Mat, DicomImage) EnhanceIndustrialXRay(
            this DicomImage dicomImage)
        {
            var pixelData = PixelDataFactory.Create(dicomImage.PixelData, 0).Rescale(dicomImage.Scale);
            if (pixelData is not GrayscalePixelDataU16 grayData)
                return (new Mat(), new Mat(), default);

            int width = dicomImage.Width;
            int height = dicomImage.Height;

            Mat srcMat = new Mat(height, width, MatType.CV_16UC1);

            unsafe
            {
                ushort* srcPtr = (ushort*)srcMat.Data;
                long srcStep = srcMat.Step() / sizeof(ushort);

                ushort* grayPtr = (ushort*)grayData.Data.ToIntPtr();
                for (int i = 0; i < height; i++)
                {
                    for (int j = 0; j < width; j++)
                    {
                        // Invert grayscale (DICOM typically uses white to represent high density).
                        srcPtr[i * srcStep + j] = (ushort)(65535 - grayPtr[i * width + j]);
                    }
                }
            }

            Mat enhancedMat = EnhanceIndustrialXRayImage(srcMat);
            DicomImage resultDicom = Convert16BitMatToDicomImage(enhancedMat);

            return (srcMat, enhancedMat, resultDicom);
        }
        #endregion
    }
}